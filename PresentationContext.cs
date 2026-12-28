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
using Tsukasa.Views.Dialogs;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SIADL.Avalonia.Dialogs;

namespace Tsukasa;

/// <summary>Shared session state used by both window roles.</summary>
public sealed partial class PresentationContext : ObservableObject
{
    private static readonly HttpClient httpClient = new();
    private bool isReorderingQueue;
    private PresentationContent? contentBeforeReorder;
    private readonly Dictionary<Video, VideoPageViewModel> videoPages = new();
    private bool videoPageCleanupPending;

    static PresentationContext()
    {
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"Tsukasa/{Assembly.GetEntryAssembly()!.GetName().Version}");
    }

    public PresentationContext()
    {
        if (!Avalonia.Controls.Design.IsDesignMode)
        {
            MpvVersion = MpvInstaller.GetInstalledVersion();
        }

        if (!IsMpvInstalled && !MpvInstaller.CanDownload)
        {
            ErrorMessage = "Install libmpv for your system and restart Tsukasa to import a ballot.";
        }

        Queue.CollectionChanged += OnQueueChanged;
        CurrentContent = Queue.Setup;
    }

    public string VersionInformation
    {
        get
        {
            var appVersion = typeof(App).Assembly.GetName().Version!.ToString(3);
            return string.Join(Environment.NewLine,
                $"Tsukasa {appVersion}",
                RuntimeInformation.FrameworkDescription,
                RuntimeInformation.OSDescription,
                MpvVersion ?? "MPV not installed");
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VersionInformation))]
    [NotifyPropertyChangedFor(nameof(IsMpvInstalled))]
    [NotifyPropertyChangedFor(nameof(ShowMpvDownload))]
    [NotifyCanExecuteChangedFor(nameof(ImportBallotCommand), nameof(AddShowCommand))]
    private partial string? MpvVersion { get; set; }

    public bool IsMpvInstalled => MpvVersion is not null;

    public bool ShowMpvDownload => !IsMpvInstalled && MpvInstaller.CanDownload;

    [ObservableProperty]
    public partial string DownloadMpvLabel { get; private set; } = "Download MPV";

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [RelayCommand]
    private async Task DownloadMpvAsync(CancellationToken cancellationToken)
    {
        ErrorMessage = null;
        DownloadMpvLabel = "Downloading MPV...";
        try
        {
            MpvVersion = await MpvInstaller.InstallAsync(httpClient, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The presenter cancels the download when it closes.
        }
        catch (Exception error)
        {
            ErrorMessage = $"Could not install MPV. {error.Message}";
        }
        finally
        {
            DownloadMpvLabel = "Download MPV";
        }
    }

    [RelayCommand(CanExecute = nameof(IsMpvInstalled))]
    private async Task ImportBallotAsync(Window owner)
    {
        ErrorMessage = null;
        try
        {
            var dialog = new BallotInputDialog();
            var json = await dialog.ShowDialog<string?>(owner);
            if (!string.IsNullOrWhiteSpace(json))
            {
                await ImportAniPointAsync(json);
            }
        }
        catch (Exception error)
        {
            ErrorMessage = $"Could not import AniPoint file. {error.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(IsMpvInstalled))]
    private async Task AddShowAsync(Window owner)
    {
        ErrorMessage = null;
        try
        {
            var dialog = new TextInputDialog("Enter the AniList anime ID:") { Title = "Add show" };
            var input = await dialog.ShowDialog<string?>(owner);
            if (input is null)
            {
                return;
            }

            if (!int.TryParse(input, out var id) || id <= 0)
            {
                ErrorMessage = "Enter a positive AniList ID number.";
                return;
            }

            var importer = new AniPointImporter(httpClient);
            var video = await importer.GetShowAsync(id);
            Queue.AddVideo(video);
        }
        catch (Exception error)
        {
            ErrorMessage = $"Could not add show. {error.Message}";
        }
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
    public partial ViewModelBase CurrentPage { get; private set; } = null!;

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
                videoPage.SeekCommand?.Execute(0);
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

    internal bool CompleteQueueReorder()
    {
        bool changed;
        try
        {
            changed = Queue.CompleteReorder();
        }
        finally
        {
            CurrentContent = contentBeforeReorder;
            contentBeforeReorder = null;
            isReorderingQueue = false;
        }

        if (changed)
        {
            UpdateSchedule();
        }

        return changed;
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

        var currentRemoved = CurrentContent is not null && e.OldItems?.Contains(CurrentContent) == true &&
            !Queue.Contains(CurrentContent);
        if (currentRemoved || e.Action == NotifyCollectionChangedAction.Reset)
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
        (ExpectedFinishTime, IsExpectedFinishTimeEstimated) =
            PresentationSchedule.Calculate(Queue, CurrentContent, CurrentPage, now);
    }

    public async Task<Video> AddVideoAsync(string filePath, string? title = null,
        IImage? coverImage = null, CancellationToken cancellationToken = default)
    {
        var metadata = await VideoMetadata.ReadAsync(filePath, cancellationToken);
        var video = new Video(metadata.FilePath, title ?? Path.GetFileNameWithoutExtension(metadata.FilePath),
            metadata.Duration, coverImage, metadata.Tracks);
        await Dispatcher.UIThread.InvokeAsync(() => Queue.AddVideo(video));
        return video;
    }

    public async Task AssignVideoFileAsync(Video video, string filePath, CancellationToken cancellationToken = default)
    {
        await video.AssignFileAsync(filePath, cancellationToken);
        if (CurrentPage is VideoPageViewModel page && page.Video == video)
        {
            page.SeekCommand?.Execute(0);
            page.Duration = video.Duration.TotalSeconds;
        }

        UpdateSchedule();
    }

    public async Task ImportAniPointAsync(string json, CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var importer = new AniPointImporter(httpClient);
        var imported = await importer.ReadAsync(stream, cancellationToken);
        // Replace the queue only after the entire import succeeds. Failed imports
        // leave the current presentation and selection intact.
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Title = imported.Title;
            Number = imported.Number;
            Queue.ReplaceContent(imported.Content);
        });
    }

    [RelayCommand]
    public void NextVideo()
    {
        var index = Queue.IndexOf(CurrentContent ?? Queue.Setup);
        if (index >= 0 && index + 1 < Queue.Count)
        {
            ShowContent(Queue[index + 1]);
        }
    }

    [RelayCommand]
    private void PreviousVideo()
    {
        // Back skips the current video's own transition.
        for (var index = Queue.IndexOf(CurrentContent ?? Queue.Setup) - 1; index >= 0; index--)
        {
            if (Queue[index] is Video or QueueSetup)
            {
                ShowContent(Queue[index]);
                return;
            }
        }
    }

    public void ShowContent(PresentationContent content)
    {
        Dispatcher.UIThread.VerifyAccess();
        CurrentContent = content;
    }
}
