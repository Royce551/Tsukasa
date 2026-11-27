using System;
using Tsukasa.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Tsukasa.Views.Presenter;

public partial class VideoPageView : UserControl
{
    public VideoPageView()
    {
        InitializeComponent();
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

        LoadSubtitleButton.IsEnabled = false;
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
        finally
        {
            LoadSubtitleButton.IsEnabled = true;
        }
    }
}
