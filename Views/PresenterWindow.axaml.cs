using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Akane.Views;

public partial class PresenterWindow : Window
{
    public PresenterWindow()
    {
        InitializeComponent();
    }

    public event EventHandler? ContentFullscreenRequested;

    public event EventHandler? ArrangeWindowsRequested;

    private void ArrangeWindowsClicked(object? sender, RoutedEventArgs e)
    {
        ArrangeWindowsRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ContentFullscreenClicked(object? sender, RoutedEventArgs e)
    {
        ContentFullscreenRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void BrowseVideoClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PresentationContext presentation)
        {
            return;
        }

        BrowseButton.IsEnabled = false;
        BrowseError.IsVisible = false;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open video",
                AllowMultiple = false
            });

            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path)
            {
                return;
            }

            var video = await presentation.AddVideoAsync(path);
            presentation.ShowVideo(video);
        }
        catch (Exception error)
        {
            // Picker and metadata failures must be surfaced at this async UI boundary.
            BrowseError.Text = $"Could not open video. {error.Message}";
            BrowseError.IsVisible = true;
        }
        finally
        {
            BrowseButton.IsEnabled = true;
        }
    }
}
