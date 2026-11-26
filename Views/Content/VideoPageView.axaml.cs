using Akane.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace Akane.Views.Content;

public partial class VideoPageView : UserControl
{
    private Controls.MpvVideoPlayer? _subscribedPlayer;

    public VideoPageView()
    {
        InitializeComponent();
        InitializeComponentState();
        DataContextChanged += (_, _) => PublishPlaybackState();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        InitializeComponentState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_subscribedPlayer != null)
        {
            _subscribedPlayer.PropertyChanged -= OnPlaybackPropertyChanged;
        }

        // A rapid return can already have a new view for this page. The outgoing view
        // must not clear that new player's commands or publish its own teardown state.
        if (DataContext is VideoPageViewModel page && ReferenceEquals(page.PlayCommand, Player.PlayCommand))
        {
            page.PlayCommand = null;
            page.StopCommand = null;
            page.HasMedia = false;
            page.CanSeek = false;
            page.Status = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void InitializeComponentState()
    {
        // HotAvalonia reruns this after replacing the XAML tree, without rerunning the constructor.
        if (_subscribedPlayer != null)
        {
            _subscribedPlayer.PropertyChanged -= OnPlaybackPropertyChanged;
        }

        _subscribedPlayer = Player;
        _subscribedPlayer.PropertyChanged += OnPlaybackPropertyChanged;
        PublishPlaybackState();
    }

    private void OnPlaybackPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == Controls.MpvVideoPlayer.DurationProperty ||
            args.Property == Controls.MpvVideoPlayer.CanSeekProperty ||
            args.Property == Controls.MpvVideoPlayer.HasMediaProperty ||
            args.Property == Controls.MpvVideoPlayer.StatusProperty ||
            args.Property == Controls.MpvVideoPlayer.TracksProperty)
        {
            PublishPlaybackState();
        }
    }

    private void PublishPlaybackState()
    {
        if (DataContext is VideoPageViewModel page)
        {
            page.Duration = Player.Duration ?? page.Video.Duration.TotalSeconds;
            page.CanSeek = Player.CanSeek;
            page.HasMedia = Player.HasMedia;
            page.Status = Player.Status;
            // HasMedia can arrive before the populated track list. Publishing an empty
            // list would clear the preset selection through the presenter's TwoWay binding.
            if (Player.Tracks.Count > 0)
            {
                page.Video.Tracks = Player.Tracks;
            }
            page.PlayCommand = Player.PlayCommand;
            page.StopCommand = Player.StopCommand;
        }
    }
}
