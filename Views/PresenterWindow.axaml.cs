using System;
using System.Linq;
using Akane.Models;
using Akane.Views.Dialogs;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Akane.Views;

public partial class PresenterWindow : Window
{
    private readonly DispatcherTimer scheduleTimer;

    public PresenterWindow()
    {
        InitializeComponent();
        scheduleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        scheduleTimer.Tick += UpdateSchedule;
        Opened += (_, _) =>
        {
            UpdateSchedule(this, EventArgs.Empty);
            scheduleTimer.Start();
        };
        Closed += (_, _) => scheduleTimer.Stop();
    }

    private void UpdateSchedule(object? sender, EventArgs e)
    {
        if (DataContext is PresentationContext presentation)
        {
            presentation.UpdateSchedule();
        }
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

    private static string? GetDroppedFilePath(DragEventArgs e)
    {
        var files = e.DataTransfer.TryGetFiles()?.ToArray();
        if (files is not { Length: 1 } || files[0] is not IStorageFile file)
        {
            return null;
        }

        return file.TryGetLocalPath();
    }

    private void VideoEntryDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;
        if (sender is Control { DataContext: Video { IsImportingFile: false } } && GetDroppedFilePath(e) != null)
        {
            e.DragEffects = DragDropEffects.Copy;
        }

        e.Handled = true;
    }

    private async void VideoEntryDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (sender is not Control { DataContext: Video video } || video.IsImportingFile ||
            DataContext is not PresentationContext presentation || GetDroppedFilePath(e) is not { } path)
        {
            return;
        }

        BrowseError.IsVisible = false;
        try
        {
            await presentation.AssignVideoFileAsync(video, path);
        }
        catch (Exception error)
        {
            BrowseError.Text = $"Could not import video file. {error.Message}";
            BrowseError.IsVisible = true;
        }
    }

    private async void ImportAniPointClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PresentationContext presentation)
        {
            return;
        }

        ImportButton.IsEnabled = false;
        BrowseError.IsVisible = false;
        try
        {
            var dialog = new TextInputDialog("Paste the AniPoint JSON:");
            var json = await dialog.ShowDialog<string?>(this);
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            await presentation.ImportAniPointAsync(json);
        }
        catch (Exception error)
        {
            // Dialog and import failures must be surfaced at this async UI boundary.
            BrowseError.Text = $"Could not import AniPoint file. {error.Message}";
            BrowseError.IsVisible = true;
        }
        finally
        {
            ImportButton.IsEnabled = true;
        }
    }

    private void Window_Opened(object? sender, EventArgs e) => ArrangeWindowsRequested?.Invoke(null, EventArgs.Empty);
}
