using System;
using Akane.Views.Dialogs;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Akane.Views;

public partial class PresenterWindow : Window
{
    private readonly DispatcherTimer _scheduleTimer;

    public PresenterWindow()
    {
        InitializeComponent();
        _scheduleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _scheduleTimer.Tick += UpdateSchedule;
        Opened += (_, _) =>
        {
            UpdateSchedule(this, EventArgs.Empty);
            _scheduleTimer.Start();
        };
        Closed += (_, _) => _scheduleTimer.Stop();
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
}
