using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Akane.Models;
using Akane.Services;
using Akane.ViewModels;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akane;

/// <summary>Shared session state used by both window roles.</summary>
public sealed partial class PresentationContext : ObservableObject
{
    private readonly Dictionary<Video, VideoPageViewModel> _videoPages = new();

    public PresentationContext()
    {
        CurrentPage = new QueueSetupPageViewModel(this);
        Queue.CollectionChanged += OnQueueChanged;
    }

    public ObservableCollection<PresentationContent> Queue { get; } = new();

    [ObservableProperty]
    public partial ViewModelBase CurrentPage { get; private set; }

    [ObservableProperty]
    public partial PresentationContent? CurrentContent { get; set; }

    partial void OnCurrentContentChanged(PresentationContent? value)
    {
        if (CurrentPage is VideoPageViewModel previousVideoPage)
        {
            previousVideoPage.IsPaused = true;
        }

        switch (value)
        {
            case null:
                CurrentPage = new QueueSetupPageViewModel(this);
                break;
            case Video video:
                var videoPage = GetVideoPage(video);
                CurrentPage = videoPage;
                videoPage.IsPaused = false;
                break;
            case Transition transition:
                CurrentPage = new TransitionPageViewModel(this, transition);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported presentation content.");
        }
    }

    public VideoPageViewModel GetVideoPage(Video video)
    {
        if (!_videoPages.TryGetValue(video, out var page))
        {
            // Cache settings and track choices without constructing a video control or renderer.
            page = new VideoPageViewModel(this)
            {
                Video = video,
                Duration = video.Duration.TotalSeconds,
                Tracks = video.Tracks,
                IsPaused = true
            };
            _videoPages.Add(video, page);
        }

        return page;
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Reordering preserves each video's settings and track choices.
        foreach (var video in Queue.OfType<Video>())
        {
            GetVideoPage(video);
        }

        if (CurrentContent != null && e.OldItems?.Contains(CurrentContent) == true && !Queue.Contains(CurrentContent))
        {
            CurrentContent = null;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            CurrentContent = null;
        }

        var removedVideos = _videoPages.Keys.Where(video => !Queue.Contains(video) && video != CurrentContent).ToArray();
        foreach (var video in removedVideos)
        {
            _videoPages.Remove(video);
        }
    }

    public async Task<Video> AddVideoAsync(string filePath, string? title = null,
        IImage? coverImage = null, CancellationToken cancellationToken = default)
    {
        var video = await VideoMetadata.ReadAsync(filePath, title, coverImage, cancellationToken);
        await Dispatcher.UIThread.InvokeAsync(() => Queue.Add(video));
        return video;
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
