using System;
using Tsukasa.ViewModels;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Tsukasa.Views.Presenter;

public partial class VideoPageView : UserControl
{
    public VideoPageView()
    {
        InitializeComponent();

        // Read the slider after Avalonia handles input. Binding updates and range
        // changes can also raise ValueChanged, but must never request a seek.
        SeekBar.AddHandler(PointerPressedEvent, OnSeekPointer, RoutingStrategies.Bubble, handledEventsToo: true);
        SeekBar.AddHandler(PointerMovedEvent, OnSeekPointer, RoutingStrategies.Bubble, handledEventsToo: true);
        SeekBar.AddHandler(KeyDownEvent, OnSeekKey, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnSeekPointer(object? sender, PointerEventArgs e)
    {
        if (e.GetCurrentPoint(SeekBar).Properties.IsLeftButtonPressed)
        {
            SeekFromSlider();
        }
    }

    private void OnSeekKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled)
        {
            SeekFromSlider();
        }
    }

    private void SeekFromSlider()
    {
        if (DataContext is VideoPageViewModel page && SeekBar.Value != page.Position)
        {
            page.SeekCommand?.Execute(SeekBar.Value);
        }
    }

    private async void ImportVideoClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not VideoPageViewModel page || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        VideoImportError.IsVisible = false;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Import video file",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Video files")
                    {
                        Patterns = new[] { "*.mkv", "*.mp4", "*.webm", "*.avi", "*.mov", "*.m4v", "*.ts", "*.m2ts", "*.mpg", "*.mpeg" }
                    },
                    FilePickerFileTypes.All
                }
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                await page.Presentation.AssignVideoFileAsync(page.Video, path);
            }
        }
        catch (Exception error)
        {
            VideoImportError.Text = $"Could not import video file. {error.Message}";
            VideoImportError.IsVisible = true;
        }
    }

    private async void LoadSubtitleClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not VideoPageViewModel page || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        SubtitleError.IsVisible = false;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Load subtitle file",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Subtitle files")
                    {
                        Patterns = new[] { "*.srt", "*.ass", "*.ssa", "*.vtt", "*.sub", "*.idx", "*.sup" }
                    },
                    FilePickerFileTypes.All
                }
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                await page.Video.AddSubtitleFileCommand.ExecuteAsync(path);
            }
        }
        catch (Exception error)
        {
            SubtitleError.Text = $"Could not load subtitles. {error.Message}";
            SubtitleError.IsVisible = true;
        }
    }
}
