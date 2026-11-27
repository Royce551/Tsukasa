using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

namespace Tsukasa.Animations;

/// <summary>A crossfade that keeps animating on the render thread during UI-thread media work.</summary>
public sealed class CompositorCrossFade : IPageTransition
{
    public TimeSpan Duration { get; set; } = TimeSpan.FromMilliseconds(750);

    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var outgoing = from == null ? null : ElementComposition.GetElementVisual(from);
        var incoming = to == null ? null : ElementComposition.GetElementVisual(to);
        var compositor = incoming?.Compositor ?? outgoing?.Compositor;
        if (compositor == null || Duration <= TimeSpan.Zero)
        {
            await new CrossFade(Duration).Start(from, to, cancellationToken);
            return;
        }

        if (to != null)
        {
            to.IsVisible = true;
            to.Opacity = 1;
        }

        if (from != null)
        {
            from.Opacity = 1;
        }

        // Apply animations after Avalonia synchronizes the presenters' normal
        // visual properties, so that synchronization cannot replace the fade.
        compositor.RequestCompositionUpdate(() =>
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                AnimateOpacity(outgoing, 1, 0);
                AnimateOpacity(incoming, 0, 1);
            }
        });

        // Start the completion delay after the render thread receives the animation.
        // Neither the animation nor its clock depends on UI-thread timer ticks.
        await compositor.RequestCommitAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        await Task.Delay(Duration, cancellationToken).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            // A cancelled transition may already have a new fade using these presenters.
            // Let that fade own their opacity instead of resetting it from this task.
            if (!cancellationToken.IsCancellationRequested && from != null && from != to)
            {
                from.IsVisible = false;
            }
        });
    }

    private void AnimateOpacity(CompositionVisual? visual, float start, float end)
    {
        if (visual == null)
        {
            return;
        }

        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.Duration = Duration;
        animation.InsertKeyFrame(0, start);
        animation.InsertKeyFrame(1, end);
        visual.Opacity = end;
        visual.StartAnimation(nameof(CompositionVisual.Opacity), animation);
    }
}
