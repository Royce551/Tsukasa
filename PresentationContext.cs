using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Threading;
using System.Threading.Tasks;
using Akane.Models;
using Akane.Services;
using Akane.ViewModels;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akane;

/// <summary>Shared session state used by both window roles.</summary>
public sealed partial class PresentationContext : ObservableObject
{
    public PresentationContext()
    {
        CurrentPage = new QueueSetupPageViewModel(this);
        Queue.CollectionChanged += OnQueueChanged;
    }

    public ObservableCollection<PresentationContent> Queue { get; } = new();

    [ObservableProperty]
    public partial ViewModelBase CurrentPage { get; private set; }

    [ObservableProperty]
    public partial PresentationContent? CurrentContent { get; set; }

    partial void OnCurrentContentChanged(PresentationContent? value)
    {
        if (CurrentPage is VideoPageViewModel previousVideoPage)
        {
            previousVideoPage.IsPaused = true;
        }

        switch (value)
        {
            case null:
                CurrentPage = new QueueSetupPageViewModel(this);
                break;
            case Video video:
                CurrentPage = new VideoPageViewModel(this, video);
                break;
            case Transition transition:
                CurrentPage = new TransitionPageViewModel(this, transition);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(value), value, "Unsupported presentation content.");
        }
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (CurrentContent != null && e.OldItems?.Contains(CurrentContent) == true && !Queue.Contains(CurrentContent))
        {
            CurrentContent = null;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            CurrentContent = null;
        }
    }

    public async Task<Video> AddVideoAsync(string filePath, string? title = null,
        IImage? coverImage = null, CancellationToken cancellationToken = default)
    {
        var video = await VideoMetadata.ReadAsync(filePath, title, coverImage, cancellationToken);
        await Dispatcher.UIThread.InvokeAsync(() => Queue.Add(video));
        return video;
    }

    public void ShowVideo(Video video)
    {
        ShowContent(video);
    }

    public void ShowContent(PresentationContent content)
    {
        Dispatcher.UIThread.VerifyAccess();
        CurrentContent = content;
    }
}
