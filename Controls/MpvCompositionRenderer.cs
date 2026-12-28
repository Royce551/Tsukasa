using System;
using System.Threading;
using Avalonia;
using Avalonia.Media;
using Avalonia.OpenGL;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Skia;
using Avalonia.Threading;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;
using SkiaSharp;
using static Avalonia.OpenGL.GlConsts;

namespace Tsukasa.Controls;

internal sealed class MpvCompositionRenderer(MpvOpenGlView view) : CompositionCustomVisualHandler
{
    private readonly SKPaint paint = new();
    private IGlContext? graphics;
    private int pendingFrame;
    private bool needsRender;
    private bool stopped;
    private int framebuffer;
    private int texture;
    private SKImage? image;

    // MPV can call from any thread. Only touch the visual on the compositor thread.
    private void FrameAvailable() => Interlocked.Exchange(ref pendingFrame, 1);

    public override void OnAnimationFrameUpdate()
    {
        if (stopped)
        {
            return;
        }

        if (Interlocked.Exchange(ref pendingFrame, 0) != 0)
        {
            needsRender = true;
            Invalidate();
        }

        RegisterForNextAnimationFrameUpdate();
    }

    public override void OnRender(ImmediateDrawingContext context)
    {
        if (stopped || EffectiveSize.X <= 0 || EffectiveSize.Y <= 0)
        {
            return;
        }

        using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease();
        if (lease?.GrContext is not { Backend: GRBackend.OpenGL } gr)
        {
            UseFallback();
            return;
        }

        var matrix = lease.SkCanvas.TotalMatrix;
        var width = Math.Max(1, (int)Math.Round(EffectiveSize.X * matrix.ScaleX));
        var height = Math.Max(1, (int)Math.Round(EffectiveSize.Y * matrix.ScaleY));
        var resize = image is null || image.Width != width || image.Height != height;

        // A transition can redraw the visual many times between video frames.
        if (resize || needsRender)
        {
            if (!RenderFrame(lease, width, height, resize))
            {
                return;
            }

            if (resize)
            {
                using var backend = new GRBackendTexture(width, height, false,
                    new GRGlTextureInfo(GL_TEXTURE_2D, (uint)texture, GL_RGBA8));
                image = SKImage.FromTexture(gr, backend, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888, SKAlphaType.Opaque);
            }
        }

        // Direct Skia draws bypass Avalonia's normal opacity handling.
        paint.Color = SKColors.White.WithAlpha((byte)Math.Round(lease.CurrentOpacity * 255));
        var destination = new SKRect(0, 0, (float)EffectiveSize.X, (float)EffectiveSize.Y);
        lease.SkCanvas.DrawImage(image, destination, paint);
    }

    private void UseFallback()
    {
        if (graphics is null)
        {
            stopped = true;
            paint.Dispose();
            view.RendererInitialized(false);
        }
    }

    private bool RenderFrame(ISkiaSharpApiLease lease, int width, int height, bool resize)
    {
        // The platform lease flushes Skia before raw GL calls and resets its state afterwards.
        using var platform = lease.TryLeasePlatformGraphicsApi();
        if (platform?.Context is not IGlContext glContext)
        {
            UseFallback();
            return false;
        }

        var gl = glContext.GlInterface;
        if (graphics is null)
        {
            try
            {
                view.MpvContext.StartOpenGlRendering(name => gl.GetProcAddress(name), FrameAvailable);
            }
            catch (MpvException)
            {
                UseFallback();
                return false;
            }

            graphics = glContext;
            RegisterForNextAnimationFrameUpdate();
            view.RendererInitialized(true);
        }

        if (resize)
        {
            ReleaseTexture(gl);
            CreateTexture(gl, width, height);
        }

        DrawVideo(width, height);
        gl.BindFramebuffer(GL_FRAMEBUFFER, 0);
        needsRender = false;
        view.OnFrameRendered();
        return true;
    }

    private unsafe void DrawVideo(int width, int height)
    {
        // The wrapper's OpenGlRender waits for the frame deadline. Never make the
        // shared compositor wait for one player while it is drawing other windows.
        var target = new MpvOpenglFbo { W = width, H = height, Fbo = framebuffer };
        int flipY = 1;
        int blockForTargetTime = 0;
        MpvRenderParam* parameters = stackalloc MpvRenderParam[]
        {
            new() { Type = MpvRenderParamType.OpenGlFbo, Data = &target },
            new() { Type = MpvRenderParamType.FlipY, Data = &flipY },
            new() { Type = MpvRenderParamType.BlockForTargetTime, Data = &blockForTargetTime },
            new() { Type = MpvRenderParamType.Invalid }
        };
        view.MpvContext.RenderContextRender(parameters);
    }

    private void CreateTexture(GlInterface gl, int width, int height)
    {
        texture = gl.GenTexture();
        gl.BindTexture(GL_TEXTURE_2D, texture);
        gl.TexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
        gl.TexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
        gl.TexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, width, height, 0, GL_RGBA, GL_UNSIGNED_BYTE, IntPtr.Zero);
        framebuffer = gl.GenFramebuffer();
        gl.BindFramebuffer(GL_FRAMEBUFFER, framebuffer);
        gl.FramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, texture, 0);
    }

    private void ReleaseTexture(GlInterface gl)
    {
        image?.Dispose();
        image = null;
        gl.DeleteFramebuffer(framebuffer);
        gl.DeleteTexture(texture);
    }

    public override void OnMessage(object message)
    {
        stopped = true;
        if (graphics is not null)
        {
            using var current = graphics.EnsureCurrent();
            view.MpvContext.StopRendering();
            ReleaseTexture(graphics.GlInterface);
        }

        paint.Dispose();
        Dispatcher.UIThread.Post((Action)message);
    }
}
