using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Data;

namespace Tsukasa.Controls;

public partial class MpvVideoPlayer
{
    public const int SubtitlesOff = 0;

    // The generator's attribute cannot express an empty-list default, and overriding
    // metadata on the original owner is rejected. Keep this registration explicit.
    public static readonly StyledProperty<IReadOnlyList<string>> ExternalSubtitleFilesProperty =
        AvaloniaProperty.Register<MpvVideoPlayer, IReadOnlyList<string>>(nameof(ExternalSubtitleFiles), Array.Empty<string>());

    [GeneratedStyledProperty]
    public partial string? Source { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool IsPaused { get; set; }

    [GeneratedStyledProperty(DefaultValue = 100d, DefaultBindingMode = BindingMode.TwoWay,
        ValidateMethodName = nameof(ValidateVolume))]
    public partial double Volume { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool IsMuted { get; set; }

    [GeneratedStyledProperty(DefaultValue = 1d, DefaultBindingMode = BindingMode.TwoWay,
        ValidateMethodName = nameof(ValidatePlaybackSpeed))]
    public partial double PlaybackSpeed { get; set; }

    /// <summary>Playback position in seconds. Setting it seeks once the media is seekable.</summary>
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay,
        ValidateMethodName = nameof(ValidatePosition))]
    public partial double Position { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial int? VideoTrackId { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial int? AudioTrackId { get; set; }

    /// <summary>Null selects automatically. Use SubtitlesOff to disable subtitles.</summary>
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial int? SubtitleTrackId { get; set; }

    /// <summary>Second subtitle track, displayed at the top. Off by default; null selects automatically.</summary>
    [GeneratedStyledProperty(DefaultValue = SubtitlesOff, DefaultBindingMode = BindingMode.TwoWay)]
    public partial int? SecondarySubtitleTrackId { get; set; }

    public IReadOnlyList<string> ExternalSubtitleFiles
    {
        get => GetValue(ExternalSubtitleFilesProperty);
        set => SetValue(ExternalSubtitleFilesProperty, value);
    }

    [GeneratedDirectProperty]
    public partial double? Duration { get; private set; }

    [GeneratedDirectProperty]
    public partial bool CanSeek { get; private set; }

    [GeneratedDirectProperty]
    public partial bool HasMedia { get; private set; }

    [GeneratedDirectProperty]
    public partial string? Status { get; private set; }

    [GeneratedDirectProperty]
    public partial IReadOnlyList<MpvTrack> Tracks { get; private set; } = Array.Empty<MpvTrack>();

    private static bool ValidateVolume(double value)
    {
        return double.IsFinite(value) && value is >= 0 and <= 100;
    }

    private static bool ValidatePlaybackSpeed(double value)
    {
        return double.IsFinite(value) && value is >= 0.01 and <= 100;
    }

    private static bool ValidatePosition(double value)
    {
        return double.IsFinite(value) && value >= 0;
    }
}

public sealed record MpvTrack(int Id, string Type, string Label, bool IsSelected);
