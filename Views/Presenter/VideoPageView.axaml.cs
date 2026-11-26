using System;
using Akane.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Akane.Views.Presenter;

public partial class VideoPageView : UserControl
{
    public VideoPageView()
    {
        InitializeComponent();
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
