using System;
using System.Windows.Input;
using Tsukasa.Models;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Tsukasa.ViewModels;

public partial class VideoPageViewModel : ViewModelBase, IDisposable
{
    public VideoPageViewModel(PresentationContext presentation, Video video)
    {
        Presentation = presentation;
        Video = video;
        Duration = video.Duration.TotalSeconds;

        video.PlaybackFinished += OnPlaybackFinished;
    }

    private void OnPlaybackFinished(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (Presentation.CurrentPage == this)
            {
                NextVideoCommand.Execute(null);
            }
        });
    }

    public void Dispose()
    {
        Video.PlaybackFinished -= OnPlaybackFinished;
    }

    // Presenter views can reach queue navigation and page changes through this property.
    public PresentationContext Presentation { get; }

    public Video Video { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlaying))]
    public partial bool IsPaused { get; set; }

    public bool IsPlaying => HasMedia && !IsPaused;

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
        Video.Settings.IsMuted = !Video.Settings.IsMuted;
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
        for (var index = Presentation.Queue.IndexOf(Video) - 1; index >= 0; index--)
        {
            if (Presentation.Queue[index] is Tsukasa.Models.Video or QueueSetup)
            {
                Presentation.ShowContent(Presentation.Queue[index]);
                return;
            }
        }
    }

    [RelayCommand]
    private void NextVideo()
    {
        var index = Presentation.Queue.IndexOf(Video);
        if (index >= 0 && index + 1 < Presentation.Queue.Count)
        {
            Presentation.ShowContent(Presentation.Queue[index + 1]);
        }
    }
}
