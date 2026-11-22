using System.Collections.ObjectModel;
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
public sealed class PresentationContext : ObservableObject
{
    private ViewModelBase? _currentPage;

    public PresentationContext()
    {
        // Start with an empty video page so both windows can construct their initial view.
        CurrentPage = new VideoPageViewModel(this);
    }

    public ObservableCollection<Video> Queue { get; } = new();

    public ViewModelBase? CurrentPage
    {
        get => _currentPage;
        set => SetProperty(ref _currentPage, value);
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
        Dispatcher.UIThread.VerifyAccess();
        if (CurrentPage is VideoPageViewModel videoPage)
        {
            videoPage.Video = video;
        }
        else
        {
            CurrentPage = new VideoPageViewModel(this) { Video = video };
        }
    }
}
