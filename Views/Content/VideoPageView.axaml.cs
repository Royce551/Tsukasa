using Akane.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace Akane.Views.Content;

public partial class VideoPageView : UserControl
{
    public VideoPageView()
    {
        InitializeComponent();
        Player.PropertyChanged += OnPlaybackPropertyChanged;
        DataContextChanged += (_, _) => PublishPlaybackState();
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
