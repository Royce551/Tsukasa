using System;
using System.Linq;
using Tsukasa.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Tsukasa.Views;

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
            if (Avalonia.Controls.Design.IsDesignMode)
            {
                return;
            }

            UpdateSchedule(this, EventArgs.Empty);
            scheduleTimer.Start();
        };
        Closed += (_, _) =>
        {
            scheduleTimer.Stop();
            if (DataContext is PresentationContext presentation)
            {
                presentation.DownloadMpvCommand.Cancel();
            }
        };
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

    private void QueueListBoxAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is ListBox list)
        {
            // Handle delete clicks before selection changes, including after XAML reloads.
            list.RemoveHandler(PointerPressedEvent, QueueEntryPointerPressed);
            list.AddHandler(PointerPressedEvent, QueueEntryPointerPressed, RoutingStrategies.Tunnel);
        }
    }

    private void QueueContainerPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        // Remove/insert reordering can recycle a container for a different item.
        e.Container.DataContextChanged -= QueueContainerDataContextChanged;
        e.Container.DataContextChanged += QueueContainerDataContextChanged;
        UpdateQueueContainer(e.Container);
    }

    private void QueueContainerDataContextChanged(object? sender, EventArgs e)
    {
        if (sender is Control container)
        {
            UpdateQueueContainer(container);
        }
    }

    private static void UpdateQueueContainer(Control container)
    {
        var canInteract = container.DataContext is not Transition;
        container.IsEnabled = canInteract;
        container.Focusable = canInteract;
    }

    private void QueueEntryPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not PresentationContext { IsDeleteMode: true } presentation ||
            !e.GetCurrentPoint(QueueListBox).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var container = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        if (container == null)
        {
            return;
        }

        e.Handled = true;
        // Queue setup is permanent, and transitions are removed with their videos.
        if (container.DataContext is Video video)
        {
            presentation.Queue.Remove(video);
        }
    }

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

        presentation.ErrorMessage = null;
        try
        {
            await presentation.AssignVideoFileAsync(video, path);
        }
        catch (Exception error)
        {
            presentation.ErrorMessage = $"Could not import video file. {error.Message}";
        }
    }

    private void Window_Opened(object? sender, EventArgs e) => ArrangeWindowsRequested?.Invoke(null, EventArgs.Empty);
}
