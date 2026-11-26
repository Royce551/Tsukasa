using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Data;

namespace Akane.Controls;

public partial class MpvVideoPlayer
{
    public const int SubtitlesOff = 0;

    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, string?>(nameof(Source));

    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, bool>(nameof(IsPaused), false,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> VolumeProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, double>(nameof(Volume), 100,
            defaultBindingMode: BindingMode.TwoWay, validate: value => double.IsFinite(value) && value is >= 0 and <= 100);

    public static readonly StyledProperty<bool> IsMutedProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, bool>(nameof(IsMuted), false,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> PlaybackSpeedProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, double>(nameof(PlaybackSpeed), 1,
            defaultBindingMode: BindingMode.TwoWay, validate: value => double.IsFinite(value) && value is >= 0.01 and <= 100);

    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, double>(nameof(Position), 0,
            defaultBindingMode: BindingMode.TwoWay, validate: value => double.IsFinite(value) && value >= 0);

    public static readonly StyledProperty<int?> VideoTrackIdProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, int?>(nameof(VideoTrackId),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int?> AudioTrackIdProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, int?>(nameof(AudioTrackId),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int?> SubtitleTrackIdProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, int?>(nameof(SubtitleTrackId),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<int?> SecondarySubtitleTrackIdProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, int?>(nameof(SecondarySubtitleTrackId), SubtitlesOff,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IReadOnlyList<string>> ExternalSubtitleFilesProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, IReadOnlyList<string>>(nameof(ExternalSubtitleFiles), Array.Empty<string>());

    public static readonly DirectProperty<MpvVideoPlayer, double?> DurationProperty =
        AvaloniaProperty.RegisterDirect<MpvVideoPlayer, double?>(nameof(Duration), player => player.Duration);

    public static readonly DirectProperty<MpvVideoPlayer, bool> CanSeekProperty =
        AvaloniaProperty.RegisterDirect<MpvVideoPlayer, bool>(nameof(CanSeek), player => player.CanSeek);

    public static readonly DirectProperty<MpvVideoPlayer, bool> HasMediaProperty =
        AvaloniaProperty.RegisterDirect<MpvVideoPlayer, bool>(nameof(HasMedia), player => player.HasMedia);

    public static readonly DirectProperty<MpvVideoPlayer, string?> StatusProperty =
        AvaloniaProperty.RegisterDirect<MpvVideoPlayer, string?>(nameof(Status), player => player.Status);

    public static readonly DirectProperty<MpvVideoPlayer, IReadOnlyList<MpvTrack>> TracksProperty =
        AvaloniaProperty.RegisterDirect<MpvVideoPlayer, IReadOnlyList<MpvTrack>>(nameof(Tracks), player => player.Tracks);

    private double? _duration;
    private bool _canSeek;
    private bool _hasMedia;
    private string? _status;
    private IReadOnlyList<MpvTrack> _tracks = Array.Empty<MpvTrack>();

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public bool IsPaused
    {
        get => GetValue(IsPausedProperty);
        set => SetValue(IsPausedProperty, value);
    }

    public double Volume
    {
        get => GetValue(VolumeProperty);
        set => SetValue(VolumeProperty, value);
    }

    public bool IsMuted
    {
        get => GetValue(IsMutedProperty);
        set => SetValue(IsMutedProperty, value);
    }

    public double PlaybackSpeed
    {
        get => GetValue(PlaybackSpeedProperty);
        set => SetValue(PlaybackSpeedProperty, value);
    }

    /// <summary>Playback position in seconds. Setting it seeks once the media is seekable.</summary>
    public double Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public int? VideoTrackId
    {
        get => GetValue(VideoTrackIdProperty);
        set => SetValue(VideoTrackIdProperty, value);
    }

    public int? AudioTrackId
    {
        get => GetValue(AudioTrackIdProperty);
        set => SetValue(AudioTrackIdProperty, value);
    }

    /// <summary>Null selects automatically. Use SubtitlesOff to disable subtitles.</summary>
    public int? SubtitleTrackId
    {
        get => GetValue(SubtitleTrackIdProperty);
        set => SetValue(SubtitleTrackIdProperty, value);
    }

    /// <summary>Second subtitle track, displayed at the top. Off by default; null selects automatically.</summary>
    public int? SecondarySubtitleTrackId
    {
        get => GetValue(SecondarySubtitleTrackIdProperty);
        set => SetValue(SecondarySubtitleTrackIdProperty, value);
    }

    public IReadOnlyList<string> ExternalSubtitleFiles
    {
        get => GetValue(ExternalSubtitleFilesProperty);
        set => SetValue(ExternalSubtitleFilesProperty, value);
    }

    public double? Duration
    {
        get => _duration;
        private set => SetAndRaise(DurationProperty, ref _duration, value);
    }

    public bool CanSeek
    {
        get => _canSeek;
        private set => SetAndRaise(CanSeekProperty, ref _canSeek, value);
    }

    public bool HasMedia
    {
        get => _hasMedia;
        private set => SetAndRaise(HasMediaProperty, ref _hasMedia, value);
    }

    public string? Status
    {
        get => _status;
        private set => SetAndRaise(StatusProperty, ref _status, value);
    }

    public IReadOnlyList<MpvTrack> Tracks
    {
        get => _tracks;
        private set => SetAndRaise(TracksProperty, ref _tracks, value);
    }

}

public sealed record MpvTrack(int Id, string Type, string Label, bool IsSelected);
