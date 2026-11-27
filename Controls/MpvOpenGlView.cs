using System;
using Avalonia.OpenGL;
using Avalonia.Threading;
using HanumanInstitute.LibMpv.Avalonia;

namespace Tsukasa.Controls;

/// <summary>Notifies the player once MPV's OpenGL render context is ready to load media.</summary>
internal sealed class MpvOpenGlView : OpenGlView
{
    private volatile bool isRenderContextReady;

    public bool IsRenderContextReady => isRenderContextReady;

    public event EventHandler? RenderContextReady;

    protected override void OnOpenGlInit(GlInterface gl)
    {
        base.OnOpenGlInit(gl);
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
