using System;
using Avalonia.Controls;
using Avalonia.Threading;
using Tsukasa.Controls;
using Tsukasa.ViewModels;

namespace Tsukasa.Views;

public partial class PlaybackDiagnosticsWindow : Window
{
    public PlaybackDiagnosticsWindow()
    {
        InitializeComponent();
    }

    internal PlaybackDiagnosticsWindow(Func<MpvOpenGlView?> activeRenderer) : this()
    {
        var diagnostics = new PlaybackDiagnosticsViewModel(activeRenderer);
        DataContext = diagnostics;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
        {
            var previousLog = diagnostics.MpvLog;
            diagnostics.Refresh();
            if (diagnostics.MpvLog != previousLog)
            {
                Dispatcher.UIThread.Post(LogScroll.ScrollToEnd, DispatcherPriority.Loaded);
            }
        };
        Opened += (_, _) =>
        {
            diagnostics.Start();
            timer.Start();
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            diagnostics.Dispose();
        };
    }
}
