using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tsukasa.Animations;
using Tsukasa.Models;
using Tsukasa.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VideoPageView = Tsukasa.Views.Content.VideoPageView;

namespace Tsukasa.Controls;

/// <summary>Keeps queued video surfaces attached so navigation can reuse decoded frames.</summary>
public partial class QueueContentHost : Grid
{
    private readonly Dictionary<Video, VideoPageView> videoViews = new();
    private readonly HashSet<Video> observedVideos = new();
    private readonly CompositorCrossFade crossFade = new();
    private PresentationContext? subscribedPresentation;
    private Control? currentView;
    private CancellationTokenSource? transitionCancellation;
    private bool refreshPending;

    public QueueContentHost()
    {
        ClipToBounds = true;
        Background = Brushes.Black;
        // Warm-up surfaces must be rendered to initialize OpenGL. Keep them fully
        // attached behind an opaque cover rather than hiding or detaching them.
        Children.Add(new Border { Background = Brushes.Black, ZIndex = 0 });
    }

    internal MpvOpenGlView? ActiveRenderer => (currentView as VideoPageView)?.Renderer;

    [GeneratedStyledProperty]
    public partial PresentationContext? Presentation { get; set; }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PresentationProperty && this.IsAttachedToVisualTree())
        {
            Subscribe();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Unsubscribe();
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe()
    {
        Unsubscribe();
        subscribedPresentation = Presentation;
        if (subscribedPresentation == null)
        {
            return;
        }

        subscribedPresentation.PropertyChanged += OnPresentationChanged;
        subscribedPresentation.Queue.CollectionChanged += OnQueueChanged;
        ShowCurrentPage();
        ScheduleRefresh();
    }

    private void Unsubscribe()
    {
        if (subscribedPresentation != null)
        {
            subscribedPresentation.PropertyChanged -= OnPresentationChanged;
            subscribedPresentation.Queue.CollectionChanged -= OnQueueChanged;
        }

        CancelTransition();
        foreach (var video in observedVideos)
        {
            video.PropertyChanged -= OnVideoChanged;
        }

        // Removing views lets MpvVideoPlayer release each native render context.
        foreach (var child in Children.Skip(1).ToArray())
        {
            Children.Remove(child);
        }

        videoViews.Clear();
        observedVideos.Clear();
        currentView = null;
        subscribedPresentation = null;
    }

    private void OnPresentationChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PresentationContext.CurrentPage))
        {
            ShowCurrentPage();
        }
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e) => ScheduleRefresh();

    private void OnVideoChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Video.FilePath))
        {
            ScheduleRefresh();
        }
    }

    private void ScheduleRefresh()
    {
        if (refreshPending)
        {
            return;
        }

        refreshPending = true;
        Dispatcher.UIThread.Post(RefreshQueue, DispatcherPriority.Background);
    }

    private void RefreshQueue()
    {
        refreshPending = false;
        if (subscribedPresentation is not { } presentation)
        {
            return;
        }

        var videos = presentation.Queue.OfType<Video>().ToHashSet();
        foreach (var video in observedVideos.Where(video => !videos.Contains(video)).ToArray())
        {
            video.PropertyChanged -= OnVideoChanged;
            observedVideos.Remove(video);
        }

        foreach (var video in videoViews.Keys.Where(video => !videos.Contains(video)).ToArray())
        {
            Children.Remove(videoViews[video]);
            videoViews.Remove(video);
        }

        // Subscribe even to entries awaiting a file, so dropping a file starts
        // preloading immediately.
        foreach (var video in videos)
        {
            if (observedVideos.Add(video))
            {
                video.PropertyChanged += OnVideoChanged;
            }
        }

        // Yield between player allocations so importing a whole queue does not
        // monopolize the UI thread or interrupt an existing fade.
        var next = presentation.Queue.OfType<Video>()
            .FirstOrDefault(video => video.HasVideoFile && !videoViews.ContainsKey(video));
        if (next != null)
        {
            GetVideoView(presentation.GetVideoPage(next));
            ScheduleRefresh();
        }
    }

    private VideoPageView GetVideoView(VideoPageViewModel page)
    {
        if (!videoViews.TryGetValue(page.Video, out var view))
        {
            view = new VideoPageView { DataContext = page, ZIndex = -1 };
            videoViews.Add(page.Video, view);
            Children.Add(view);
        }

        return view;
    }

    private void ShowCurrentPage()
    {
        if (subscribedPresentation is not { } presentation)
        {
            return;
        }

        Control incoming = presentation.CurrentPage is VideoPageViewModel videoPage
            ? GetVideoView(videoPage)
            : new ContentControl
            {
                Content = presentation.CurrentPage,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch
            };
        if (incoming == currentView)
        {
            return;
        }

        CancelTransition();
        var outgoing = currentView;
        // Rapid navigation can leave more than one outgoing page. Only the most
        // recent pair participates in the new fade.
        foreach (var child in Children.Skip(1).Where(child => child != incoming && child != outgoing).ToArray())
        {
            if (child is VideoPageView)
            {
                child.ZIndex = -1;
            }
            else
            {
                Children.Remove(child);
            }
        }

        if (!Children.Contains(incoming))
        {
            Children.Add(incoming);
        }

        incoming.ZIndex = 2;
        incoming.IsVisible = true;
        if (outgoing != null)
        {
            outgoing.ZIndex = 1;
        }

        currentView = incoming;
        transitionCancellation = new CancellationTokenSource();
        _ = ChangePageAsync(outgoing, incoming, transitionCancellation.Token);
    }

    private async Task ChangePageAsync(Control? outgoing, Control incoming, CancellationToken cancellationToken)
    {
        try
        {
            await crossFade.Start(outgoing, incoming, true, cancellationToken);
            if (outgoing is VideoPageView videoView)
            {
                outgoing.ZIndex = -1;
                // Rewind only after the last frame has faded away. Reload media
                // that reached EOF so revisiting it is also a warm start.
                videoView.Preload();
            }
            else if (outgoing != null)
            {
                Children.Remove(outgoing);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The next navigation owns the layers and their animations now.
        }
    }

    private void CancelTransition()
    {
        transitionCancellation?.Cancel();
        transitionCancellation?.Dispose();
        transitionCancellation = null;
    }
}
