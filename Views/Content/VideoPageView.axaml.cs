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
            page.Duration = Player.Duration;
            page.CanSeek = Player.CanSeek;
            page.HasMedia = Player.HasMedia;
            page.Status = Player.Status;
            page.Tracks = Player.Tracks;
            page.PlayCommand = Player.PlayCommand;
            page.StopCommand = Player.StopCommand;
        }
    }
}
