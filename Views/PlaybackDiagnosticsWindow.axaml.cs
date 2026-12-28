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
        var diagnostics = new PlaybackDiagnosticsViewModel();
        DataContext = diagnostics;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => diagnostics.Update(activeRenderer());
        timer.Start();
        Closed += (_, _) =>
        {
            timer.Stop();
            diagnostics.Dispose();
        };
    }
}
