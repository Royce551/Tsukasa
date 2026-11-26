using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Akane.Controls;
using Akane.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akane.ViewModels;

public partial class VideoPageViewModel : ViewModelBase
{
    public VideoPageViewModel(PresentationContext presentation)
    {
        Presentation = presentation;
    }

    // Presenter views can reach queue navigation and page changes through this property.
    public PresentationContext Presentation { get; }

    [ObservableProperty]
    public partial Video? Video { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying))]
    public partial bool IsPaused { get; set; }

    public bool IsPlaying => HasMedia && !IsPaused;

    [ObservableProperty]
    public partial double Volume { get; set; } = 100;

    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    [ObservableProperty]
    public partial double PlaybackSpeed { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionString))]
    public partial double Position { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationString))]
    public partial double? Duration { get; set; }

    public string PositionString => FormatPlaybackTime(Position);

    public string DurationString => FormatPlaybackTime(Duration);

    private static string FormatPlaybackTime(double? seconds)
    {
        if (seconds is not double value || !double.IsFinite(value) || value < 0)
        {
            return "--:--";
        }

        var time = TimeSpan.FromSeconds(value);
        if (time.TotalHours >= 1)
        {
            return $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}";
        }

        return $"{time.Minutes}:{time.Seconds:00}";
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SkipBackCommand))]
    [NotifyCanExecuteChangedFor(nameof(SkipForwardCommand))]
    public partial bool CanSeek { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying))]
    public partial bool HasMedia { get; set; }

    [ObservableProperty]
    public partial string? Status { get; set; }

    [ObservableProperty]
    public partial int? VideoTrackId { get; set; }

    [ObservableProperty]
    public partial int? AudioTrackId { get; set; }

    [ObservableProperty]
    public partial int? SubtitleTrackId { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MpvTrack> Tracks { get; set; } = Array.Empty<MpvTrack>();

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> VideoTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic") };

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> AudioTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic") };

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> SubtitleTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic"), new TrackChoice(MpvVideoPlayer.SubtitlesOff, "Off") };

    partial void OnTracksChanged(IReadOnlyList<MpvTrack> value)
    {
        // MPV reports reconfiguration after a selection. Preserve ItemsSource when only
        // IsSelected changed so selection is not cleared and written back to MPV.
        var videoTracks = GetTrackChoices("Video");
        var audioTracks = GetTrackChoices("Audio");
        var subtitleTracks = GetTrackChoices("Subtitle");
        if (!VideoTracks.SequenceEqual(videoTracks))
        {
            VideoTracks = videoTracks;
        }

        if (!AudioTracks.SequenceEqual(audioTracks))
        {
            AudioTracks = audioTracks;
        }

        if (!SubtitleTracks.SequenceEqual(subtitleTracks))
        {
            SubtitleTracks = subtitleTracks;
        }
    }

    private IReadOnlyList<TrackChoice> GetTrackChoices(string type)
    {
        var choices = new List<TrackChoice> { new(null, "Automatic") };
        if (type == "Subtitle")
        {
            choices.Add(new TrackChoice(MpvVideoPlayer.SubtitlesOff, "Off"));
        }

        choices.AddRange(Tracks.Where(track => track.Type == type)
            .Select(track => new TrackChoice(track.Id, track.Label)));
        return choices;
    }

    [ObservableProperty]
    public partial ICommand? PlayCommand { get; set; }

    [ObservableProperty]
    public partial ICommand? StopCommand { get; set; }

    [RelayCommand]
    private void TogglePause()
    {
        if (HasMedia)
        {
            IsPaused = !IsPaused;
        }
        else
        {
            PlayCommand?.Execute(null);
        }
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
    }

    [RelayCommand(CanExecute = nameof(CanSeek))]
    private void SkipBack()
    {
        Position = Math.Max(0, Position - 10);
    }

    [RelayCommand(CanExecute = nameof(CanSeek))]
    private void SkipForward()
    {
        Position = Math.Min(Duration ?? double.MaxValue, Position + 10);
    }

    [RelayCommand]
    private void PreviousVideo()
    {
        if (Video == null)
        {
            return;
        }

        var index = Presentation.Queue.IndexOf(Video);
        if (index > 0)
        {
            Presentation.ShowContent(Presentation.Queue[index - 1]);
        }
    }

    [RelayCommand]
    private void NextVideo()
    {
        if (Video == null)
        {
            return;
        }

        var index = Presentation.Queue.IndexOf(Video);
        if (index >= 0 && index + 1 < Presentation.Queue.Count)
        {
            Presentation.ShowContent(Presentation.Queue[index + 1]);
        }
    }
}

public sealed record TrackChoice(int? Id, string Label);
