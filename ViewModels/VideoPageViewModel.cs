using System;
using System.Collections.Generic;
using System.Windows.Input;
using Akane.Controls;
using Akane.Models;
using CommunityToolkit.Mvvm.ComponentModel;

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
    public partial bool IsPaused { get; set; }

    [ObservableProperty]
    public partial double Volume { get; set; } = 100;

    [ObservableProperty]
    public partial bool IsMuted { get; set; }

    [ObservableProperty]
    public partial double PlaybackSpeed { get; set; } = 1;

    [ObservableProperty]
    public partial double Position { get; set; }

    [ObservableProperty]
    public partial double? Duration { get; set; }

    [ObservableProperty]
    public partial bool CanSeek { get; set; }

    [ObservableProperty]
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
    public partial ICommand? PlayCommand { get; set; }

    [ObservableProperty]
    public partial ICommand? StopCommand { get; set; }
}
