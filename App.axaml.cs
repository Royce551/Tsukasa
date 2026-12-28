using System;
using System.Linq;
using Tsukasa.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;

namespace Tsukasa;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
#endif
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var presentation = new PresentationContext();
            var presenterWindow = new PresenterWindow { DataContext = presentation };
            PlaybackDiagnosticsWindow? diagnostics = null;
            var contentWindow = new ContentWindow { DataContext = presentation };
            presenterWindow.AddHandler(InputElement.KeyDownEvent, OpenDiagnostics, RoutingStrategies.Tunnel);
            contentWindow.AddHandler(InputElement.KeyDownEvent, OpenDiagnostics, RoutingStrategies.Tunnel);
            var previousContentState = WindowState.Normal;
            var contentClosed = false;
            contentWindow.Closed += ContentWindowClosed;

            void OpenDiagnostics(object? sender, KeyEventArgs e)
            {
                if (e.Key != Key.F10 || e.KeyModifiers != KeyModifiers.None)
                {
                    return;
                }

                e.Handled = true;
                if (diagnostics is null)
                {
                    diagnostics = new PlaybackDiagnosticsWindow(() => contentWindow.ContentHost.ActiveRenderer);
                    diagnostics.Closed += (_, _) => diagnostics = null;
                    diagnostics.Show(presenterWindow);
                }
                else
                {
                    diagnostics.Activate();
                }
            }

            void ContentWindowClosed(object? sender, EventArgs e)
            {
                contentClosed = true;
            }

            presenterWindow.ContentFullscreenRequested += (_, _) =>
            {
                if (!contentWindow.IsVisible)
                {
                    return;
                }

                if (contentWindow.WindowState == WindowState.FullScreen)
                {
                    contentWindow.WindowState = previousContentState;
                }
                else
                {
                    // Restore the previous normal or maximized state when leaving fullscreen.
                    previousContentState = contentWindow.WindowState;
                    contentWindow.WindowState = WindowState.FullScreen;
                }
            };

            presenterWindow.ArrangeWindowsRequested += (_, _) =>
            {
                var primaryScreen = presenterWindow.Screens.Primary;
                if (primaryScreen == null)
                {
                    return;
                }

                if (contentClosed)
                {
                    contentWindow = new ContentWindow { DataContext = presentation };
                    contentWindow.Closed += ContentWindowClosed;
                    contentWindow.AddHandler(InputElement.KeyDownEvent, OpenDiagnostics, RoutingStrategies.Tunnel);
                    contentClosed = false;
                    previousContentState = WindowState.Normal;
                    contentWindow.Show(presenterWindow);
                }

                ArrangeWindow(presenterWindow, primaryScreen, WindowState.Maximized);

                var contentScreen = presenterWindow.Screens.All.FirstOrDefault(screen => !screen.IsPrimary);
                if (contentScreen != null)
                {
                    // Preserve the fullscreen toggle's restore state when arranging repeatedly.
                    if (contentWindow.WindowState != WindowState.FullScreen)
                    {
                        previousContentState = contentWindow.WindowState;
                        if (previousContentState == WindowState.Minimized)
                        {
                            previousContentState = WindowState.Normal;
                        }
                    }

                    ArrangeWindow(contentWindow, contentScreen, WindowState.FullScreen);
                }

                presenterWindow.Activate();
            };

            desktop.MainWindow = presenterWindow;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            presenterWindow.Opened += (_, _) => contentWindow.Show(presenterWindow);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ArrangeWindow(Window window, Screen screen, WindowState state)
    {
        // Move a restored window first so maximizing/fullscreen uses the destination monitor.
        window.WindowState = WindowState.Normal;
        window.Position = screen.WorkingArea.Position;

        // Fit the restored frame on the destination, including decorations and its DPI scale.
        var frameSize = window.FrameSize ?? window.ClientSize;
        var decorationWidth = frameSize.Width - window.ClientSize.Width;
        var decorationHeight = frameSize.Height - window.ClientSize.Height;
        window.Width = Math.Min(window.Width, screen.WorkingArea.Width / screen.Scaling - decorationWidth);
        window.Height = Math.Min(window.Height, screen.WorkingArea.Height / screen.Scaling - decorationHeight);
        window.WindowState = state;
    }
}
