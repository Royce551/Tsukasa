using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Tsukasa.Models;

public sealed partial class VideoSettings : ObservableObject
{
    [ObservableProperty]
    public partial double Volume { get; set; } = 100;

    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    [ObservableProperty]
    public partial double PlaybackSpeed { get; set; } = 1;

    [ObservableProperty]
    public partial int? VideoTrackId { get; set; }

    [ObservableProperty]
    public partial int? AudioTrackId { get; set; }

    [ObservableProperty]
    public partial int? SubtitleTrackId { get; set; }

    [ObservableProperty]
    public partial int? SecondarySubtitleTrackId { get; set; } = Controls.MpvVideoPlayer.SubtitlesOff;

    [ObservableProperty]
    public partial IReadOnlyList<string> ExternalSubtitleFiles { get; internal set; } = Array.Empty<string>();
}
