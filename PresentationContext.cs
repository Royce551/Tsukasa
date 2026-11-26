using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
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
    private static readonly HttpClient ImportHttpClient = new();

    static PresentationContext()
    {
        ImportHttpClient.DefaultRequestHeaders.UserAgent.ParseAdd($"Akane/{Assembly.GetEntryAssembly()!.GetName().Version}");
    }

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

    public async Task ImportAniPointAsync(string json, CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var importer = new AniPointImporter(ImportHttpClient);
        var content = await importer.ReadAsync(stream, cancellationToken);
        // Replace the queue only after the entire import succeeds. Failed imports
        // leave the current presentation and selection intact.
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Queue.Clear();
            foreach (var item in content)
            {
                Queue.Add(item);
            }
        });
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
