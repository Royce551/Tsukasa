using Akane.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Akane;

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
            var contentWindow = new ContentWindow { DataContext = presentation };
            var previousContentState = WindowState.Normal;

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

            desktop.MainWindow = presenterWindow;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            presenterWindow.Opened += (_, _) => contentWindow.Show(presenterWindow);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
