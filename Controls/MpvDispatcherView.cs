using System;
using System.Threading;
using Avalonia.OpenGL;
using Avalonia.Threading;
using HanumanInstitute.LibMpv.Avalonia;
using HanumanInstitute.LibMpv.Core;

namespace Tsukasa.Controls;

/// <summary>Notifies the player once MPV's OpenGL render context is ready to load media.</summary>
internal sealed class MpvDispatcherView : OpenGlView
{
    // MPV holds a native function pointer, so keep the delegate alive with the view.
    private readonly MpvRenderContextSetUpdateCallbackCallback updateCallback;
    private int frameRequestPending;
    private volatile bool isRenderContextReady;

    public unsafe MpvDispatcherView()
    {
        updateCallback = _ => QueueFrame();
    }

    public bool IsRenderContextReady => isRenderContextReady;

    public event EventHandler? RenderContextReady;
    internal event Action? FrameRendered;

    private void QueueFrame()
    {
        if (Interlocked.Exchange(ref frameRequestPending, 1) == 0)
        {
            Dispatcher.UIThread.Post(RequestFrame, DispatcherPriority.Render);
        }
    }

    private void RequestFrame()
    {
        Interlocked.Exchange(ref frameRequestPending, 0);
        if (isRenderContextReady)
        {
            RequestNextFrameRendering();
        }
    }

    protected override void OnOpenGlRender(GlInterface gl, int framebuffer)
    {
        base.OnOpenGlRender(gl, framebuffer);
        FrameRendered?.Invoke();
    }

    protected override unsafe void OnOpenGlInit(GlInterface gl)
    {
        base.OnOpenGlInit(gl);

        // OpenGlView queues each update at background priority, behind UI input.
        // Replace only its scheduling callback and leave GL ownership with the wrapper.
        MpvContext.RenderContextSetUpdateCallback(updateCallback, null);
        isRenderContextReady = true;

        // MPV commands must run outside the GL callback. Posting also allows
        // the owner to discard this notification after detachment or shutdown.
        Dispatcher.UIThread.Post(() =>
        {
            if (isRenderContextReady)
            {
                RenderContextReady?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        isRenderContextReady = false;
        base.OnOpenGlDeinit(gl);
    }
}
