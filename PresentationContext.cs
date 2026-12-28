using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Tsukasa.Models;
using Tsukasa.Services;
using Tsukasa.ViewModels;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using HanumanInstitute.LibMpv;

namespace Tsukasa;

/// <summary>Shared session state used by both window roles.</summary>
public sealed partial class PresentationContext : ObservableObject
{
    private static readonly HttpClient importHttpClient = new();
    private bool isReorderingQueue;
    private PresentationContent? contentBeforeReorder;
    private readonly Dictionary<Video, VideoPageViewModel> videoPages = new();
    private bool videoPageCleanupPending;

    static PresentationContext()
    {
        importHttpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"Tsukasa/{Assembly.GetEntryAssembly()!.GetName().Version}");
    }

    public PresentationContext()
    {
        CurrentPage = new QueueSetupPageViewModel(this);
        Queue.CollectionChanged += OnQueueChanged;
        CurrentContent = Queue.Setup;
    }

    public string VersionInformation
    {
        get
        {
            var appVersion = typeof(App).Assembly.GetName().Version!.ToString(3);
            var mpvVersion = "MPV not installed";
            // Avoid initializing the native loader before MPV has been downloaded.
            if (!Avalonia.Controls.Design.IsDesignMode && MpvInstaller.IsInstalled())
            {
                using var context = new MpvContext();
                mpvVersion = context.MpvVersion.Get();
            }

            return string.Join(Environment.NewLine,
                $"Tsukasa {appVersion}",
                RuntimeInformation.FrameworkDescription,
                RuntimeInformation.OSDescription,
                mpvVersion);
        }
    }

    public void RefreshVersionInformation()
    {
        OnPropertyChanged(nameof(VersionInformation));
    }

    public PresentationQueue Queue { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPresentationInfo))]
    public partial string? Title { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPresentationInfo))]
    public partial int? Number { get; private set; }

    public bool HasPresentationInfo => !string.IsNullOrWhiteSpace(Title) && Number.HasValue;

    [ObservableProperty]
    public partial bool IsDeleteMode { get; set; }

    [ObservableProperty]
    public partial ViewModelBase CurrentPage { get; private set; }

    [ObservableProperty]
    public partial PresentationContent? CurrentContent { get; set; }

    [ObservableProperty]
    public partial DateTimeOffset? ExpectedFinishTime { get; private set; }

    [ObservableProperty]
    public partial bool IsExpectedFinishTimeEstimated { get; private set; }

    partial void OnCurrentContentChanged(PresentationContent? value)
    {
        if (isReorderingQueue)
        {
            return;
        }

        if (value == null)
        {
            CurrentContent = Queue.Setup;
            return;
        }

        if (CurrentPage is VideoPageViewModel previousVideoPage)
        {
            previousVideoPage.IsPaused = true;
        }

        if (CurrentPage is TransitionPageViewModel previousTransitionPage)
        {
            previousTransitionPage.Stop();
        }

        switch (value)
        {
            case QueueSetup:
                CurrentPage = new QueueSetupPageViewModel(this);
                break;
            case Video video:
                var videoPage = GetVideoPage(video);
                videoPage.Position = 0;
                CurrentPage = videoPage;
                videoPage.IsPaused = false;
                videoPage.PlayCommand?.Execute(null);
                break;
            case Transition transition:
                var transitionPage = new TransitionPageViewModel(this, transition);
                CurrentPage = transitionPage;
                transitionPage.Start();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported presentation content.");
        }

        UpdateSchedule();
    }

    internal VideoPageViewModel GetVideoPage(Video video)
    {
        if (!videoPages.TryGetValue(video, out var page))
        {
            page = new VideoPageViewModel(this, video) { IsPaused = true };
            videoPages.Add(video, page);
        }

        return page;
    }

    internal void BeginQueueReorder()
    {
        contentBeforeReorder = CurrentContent;
        isReorderingQueue = true;
        Queue.BeginReorder();
    }

    internal void CompleteQueueReorder()
    {
        try
        {
            Queue.CompleteReorder();
        }
        finally
        {
            CurrentContent = contentBeforeReorder;
            contentBeforeReorder = null;
            isReorderingQueue = false;
            UpdateSchedule();
        }
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Reordering can temporarily remove an entry. Release pages only after
        // the collection has settled, so moving a video preserves its player.
        if (!videoPageCleanupPending)
        {
            videoPageCleanupPending = true;
            Dispatcher.UIThread.Post(() =>
            {
                videoPageCleanupPending = false;
                foreach (var video in videoPages.Keys.Where(video => !Queue.Contains(video)).ToArray())
                {
                    videoPages[video].Dispose();
                    videoPages.Remove(video);
                }
            }, DispatcherPriority.Background);
        }

        if (isReorderingQueue)
        {
            return;
        }

        if (CurrentContent != null && e.OldItems?.Contains(CurrentContent) == true && !Queue.Contains(CurrentContent))
        {
            CurrentContent = Queue.Setup;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            CurrentContent = Queue.Setup;
        }

        UpdateSchedule();
    }

    public void UpdateSchedule()
    {
        UpdateSchedule(DateTimeOffset.Now);
    }

    internal void UpdateSchedule(DateTimeOffset now)
    {
        var currentIndex = CurrentContent == null ? -1 : Queue.IndexOf(CurrentContent);
        var cursor = now;
        var isEstimated = false;
        for (var index = 0; index < Queue.Count; index++)
        {
            var content = Queue[index];
            if (content is QueueSetup)
            {
                content.UpdateSchedule(null, null, false);
                continue;
            }

            if (index < currentIndex)
            {
                // Earlier entries no longer contribute to the remaining playback schedule.
                content.UpdateSchedule(null, null, false);
                continue;
            }

            var start = cursor;
            var seconds = content.Duration.TotalSeconds;
            if (content is Video video)
            {
                var position = 0d;
                if (index == currentIndex && CurrentPage is VideoPageViewModel page)
                {
                    seconds = page.Duration ?? seconds;
                    position = Math.Clamp(page.Position, 0, seconds);
                }

                var speed = video.Settings.PlaybackSpeed;
                cursor += TimeSpan.FromSeconds((seconds - position) / speed);
                start -= TimeSpan.FromSeconds(position / speed);
                isEstimated |= video.IsDurationEstimated;
            }
            else
            {
                cursor += content.Duration;
            }

            // An estimated length also makes all subsequent queue times estimates.
            content.UpdateSchedule(start, cursor, isEstimated);
        }

        ExpectedFinishTime = Queue.Count == 1 ? null : cursor;
        IsExpectedFinishTimeEstimated = isEstimated;
    }

    public async Task<Video> AddVideoAsync(string filePath, string? title = null,
        IImage? coverImage = null, CancellationToken cancellationToken = default)
    {
        var video = await VideoMetadata.ReadAsync(filePath, title, coverImage, cancellationToken);
        await Dispatcher.UIThread.InvokeAsync(() => Queue.AddVideo(video));
        return video;
    }

    public async Task AssignVideoFileAsync(Video video, string filePath, CancellationToken cancellationToken = default)
    {
        await video.AssignFileAsync(filePath, cancellationToken);
        if (CurrentPage is VideoPageViewModel page && page.Video == video)
        {
            page.Position = 0;
            page.Duration = video.Duration.TotalSeconds;
        }

        UpdateSchedule();
    }

    public async Task ImportAniPointAsync(string json, CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var importer = new AniPointImporter(importHttpClient);
        var imported = await importer.ReadAsync(stream, cancellationToken);
        // Replace the queue only after the entire import succeeds. Failed imports
        // leave the current presentation and selection intact.
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Title = imported.Title;
            Number = imported.Number;
            Queue.Clear();
            foreach (var item in imported.Content)
            {
                Queue.Add(item);
            }
        });
    }

    public void ShowVideo(Video video)
    {
        ShowContent(video);
    }

    public void ShowContent(PresentationContent content)
    {
        Dispatcher.UIThread.VerifyAccess();
        CurrentContent = content;
    }
}
