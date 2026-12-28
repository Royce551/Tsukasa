using System;
using Tsukasa.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace Tsukasa.Views.Content;

public partial class VideoPageView : UserControl
{
    private Controls.MpvVideoPlayer? subscribedPlayer;

    public VideoPageView()
    {
        InitializeComponent();
        InitializeComponentState();
        DataContextChanged += (_, _) => PublishPlaybackState();
    }

    internal Controls.MpvOpenGlView? Renderer => Player.Renderer;

    internal void Preload() => Player.Preload();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        InitializeComponentState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribePlayer();

        // A rapid return can already have a new view for this page. The outgoing view
        // must not clear that new player's commands or publish its own teardown state.
        if (DataContext is VideoPageViewModel page && ReferenceEquals(page.PlayCommand, Player.PlayCommand))
        {
            page.PlayCommand = null;
            page.SeekCommand = null;
            page.HasMedia = false;
            page.CanSeek = false;
            page.Status = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void UnsubscribePlayer()
    {
        if (subscribedPlayer != null)
        {
            subscribedPlayer.PropertyChanged -= OnPlaybackPropertyChanged;
            subscribedPlayer.PlaybackFinished -= OnPlaybackFinished;
            subscribedPlayer = null;
        }
    }

    private void InitializeComponentState()
    {
        // HotAvalonia reruns this after replacing the XAML tree, without rerunning the constructor.
        UnsubscribePlayer();

        subscribedPlayer = Player;
        subscribedPlayer.PropertyChanged += OnPlaybackPropertyChanged;
        subscribedPlayer.PlaybackFinished += OnPlaybackFinished;
        PublishPlaybackState();
    }

    private void OnPlaybackFinished(object? sender, EventArgs e)
    {
        if (DataContext is VideoPageViewModel page)
        {
            page.Video.NotifyPlaybackFinished();
        }
    }

    private void OnPlaybackPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == Controls.MpvVideoPlayer.PositionProperty && DataContext is VideoPageViewModel page)
        {
            page.Position = Player.Position;
            return;
        }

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
            page.Position = Player.Position;
            page.PlayCommand = Player.PlayCommand;
            page.SeekCommand = Player.SeekCommand;
        }
    }
}
