using System.Collections.Specialized;
using System.Linq;
using Tsukasa.Models;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;

namespace Tsukasa.ViewModels;

public sealed partial class TransitionPageViewModel : ViewModelBase
{
    private readonly DispatcherTimer timer;

    public TransitionPageViewModel(PresentationContext presentation, Transition transition)
    {
        Presentation = presentation;
        Transition = transition;
        timer = new DispatcherTimer { Interval = transition.Duration };
        timer.Tick += (_, _) =>
        {
            Stop();
            if (Presentation.CurrentPage == this)
            {
                NextVideo();
            }
        };
    }

    public PresentationContext Presentation { get; }

    public Transition Transition { get; }

    public Video Video => Transition.Video;

    /// <summary>The corresponding video's one-based position, or zero if it is not queued.</summary>
    public int VideoPosition
    {
        get
        {
            var position = 0;
            foreach (var video in Presentation.Queue.OfType<Video>())
            {
                position++;
                if (video == Transition.Video)
                {
                    return position;
                }
            }

            return 0;
        }
    }

    public int TotalVideos => Presentation.Queue.OfType<Video>().Count();

    internal void Start()
    {
        if (Avalonia.Controls.Design.IsDesignMode)
        {
            return;
        }

        Presentation.Queue.CollectionChanged += QueueChanged;
        timer.Start();
    }

    internal void Stop()
    {
        timer.Stop();
        Presentation.Queue.CollectionChanged -= QueueChanged;
    }

    private void QueueChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(VideoPosition));
        OnPropertyChanged(nameof(TotalVideos));
    }

    [RelayCommand]
    private void PreviousVideo()
    {
        var index = Presentation.Queue.IndexOf(Transition);
        if (index > 0)
        {
            Presentation.ShowContent(Presentation.Queue[index - 1]);
        }
    }

    [RelayCommand]
    private void NextVideo()
    {
        var index = Presentation.Queue.IndexOf(Transition);
        if (index >= 0 && index + 1 < Presentation.Queue.Count)
        {
            Presentation.ShowContent(Presentation.Queue[index + 1]);
        }
    }
}
