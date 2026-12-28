using System;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using HanumanInstitute.LibMpv;

namespace Tsukasa.Controls;

internal sealed class MpvOpenGlView : Decorator, IDisposable
{
    // Both paths use the wrapper's configured MPV core and the same track observers.
    private readonly MpvDispatcherView fallback = new();
    private CompositionCustomVisual? visual;
    private bool stopping;
    private bool disposed;
    private double observedPosition;

    public MpvOpenGlView()
    {
        fallback.RenderContextReady += (_, _) => NotifyReady();
        fallback.FrameRendered += OnFrameRendered;
        MpvContext.TimePos.Changed += OnTimeChanged;
    }

    public MpvContext MpvContext => fallback.MpvContext;

    // Share one native position observer between the playback timer and diagnostics.
    internal double ObservedPosition
    {
        get => Volatile.Read(ref observedPosition);
        set => Volatile.Write(ref observedPosition, value);
    }

    private void OnTimeChanged(object? sender, MpvValueChangedEventArgs<double, double> e)
    {
        if (e.NewValue is double position && position >= 0)
        {
            ObservedPosition = position;
        }
    }

    public bool IsRenderContextReady { get; private set; }
    public event EventHandler? RenderContextReady;
    internal event Action? FrameRendered;
    internal event Action<double>? SeekIssued;

    internal void OnSeekIssued(double target) => SeekIssued?.Invoke(target);

    internal void OnFrameRendered() => FrameRendered?.Invoke();

    private void NotifyReady()
    {
        IsRenderContextReady = true;
        RenderContextReady?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!stopping && Child is null)
        {
            StartRenderer();
        }
    }

    private void StartRenderer()
    {
        var compositor = ElementComposition.GetElementVisual(this)?.Compositor;
        // The wrapper handles the platform-specific display connections outside Windows.
        if (!OperatingSystem.IsWindows() || compositor is null)
        {
            Child = fallback;
            return;
        }

        var handler = new MpvCompositionRenderer(this);
        visual = compositor.CreateCustomVisual(handler);
        visual.Size = new Vector(Bounds.Width, Bounds.Height);
        ElementComposition.SetElementChildVisual(this, visual);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (visual is not null)
        {
            visual.Size = new Vector(Bounds.Width, Bounds.Height);
        }
    }

    internal void RendererInitialized(bool supported)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (visual is null)
            {
                return;
            }

            if (supported)
            {
                NotifyReady();
            }
            else
            {
                ElementComposition.SetElementChildVisual(this, null);
                visual = null;
                Child = fallback;
            }
        });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        IsRenderContextReady = false;
        if (visual is not null)
        {
            // The compositor must release the GL resources before the player frees MPV.
            stopping = true;
            visual.SendHandlerMessage((Action)RendererStopped);
            ElementComposition.SetElementChildVisual(this, null);
            visual = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void RendererStopped()
    {
        stopping = false;
        if (disposed)
        {
            fallback.Dispose();
        }
        else if (VisualRoot is not null)
        {
            StartRenderer();
        }
    }

    public void Dispose()
    {
        disposed = true;
        MpvContext.TimePos.Changed -= OnTimeChanged;
        if (!stopping)
        {
            fallback.Dispose();
        }
    }
}
