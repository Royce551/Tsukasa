using System.Linq;
using Tsukasa.Models;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactions.Draggable;
using Avalonia.Xaml.Interactivity;

namespace Tsukasa.Behaviors;

/// <summary>Reconciles queue entries after the built-in item drag behavior drops a video.</summary>
public sealed class QueueReorderBehavior : Behavior<ListBox>
{
    private PresentationContext? reorderContext;
    private bool autoScrollBeforeReorder;

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject!.AddHandler(InputElement.PointerPressedEvent, CheckDragSource, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, BeginReorder, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, CompleteReorder, RoutingStrategies.Bubble, handledEventsToo: true);
        AssociatedObject.AddHandler(InputElement.PointerCaptureLostEvent, BeginReorder, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerCaptureLostEvent, CompleteReorder, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        AssociatedObject!.RemoveHandler(InputElement.PointerPressedEvent, CheckDragSource);
        AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, BeginReorder);
        AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, CompleteReorder);
        AssociatedObject.RemoveHandler(InputElement.PointerCaptureLostEvent, BeginReorder);
        AssociatedObject.RemoveHandler(InputElement.PointerCaptureLostEvent, CompleteReorder);
        CompleteReorder(this, new RoutedEventArgs());
        base.OnDetaching();
    }

    private void CheckDragSource(object? sender, PointerPressedEventArgs e)
    {
        var source = e.Source as Avalonia.Visual;
        var row = source?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        var canDrag = row?.DataContext is Video &&
            AssociatedObject?.DataContext is PresentationContext { IsDeleteMode: false } &&
            !source!.GetVisualAncestors().Prepend(source).TakeWhile(control => control != row)
                .Any(control => control is Button or ComboBox or TextBox or ScrollBar);

        foreach (var container in AssociatedObject!.GetRealizedContainers())
        {
            foreach (var behavior in Interaction.GetBehaviors(container).OfType<ItemDragBehavior>())
            {
                behavior.IsEnabled = canDrag && container == row;
            }
        }
    }

    private void BeginReorder(object? sender, RoutedEventArgs e)
    {
        if (reorderContext == null && AssociatedObject?.DataContext is PresentationContext context)
        {
            // Tunnel runs before the row removes/inserts its video. Bubble runs
            // after the drop has also assigned SelectedIndex, so selection can be restored.
            reorderContext = context;
            // Selection changes during remove/insert must not force a layout while
            // the virtualizing panel is still processing collection notifications.
            autoScrollBeforeReorder = AssociatedObject.AutoScrollToSelectedItem;
            AssociatedObject.AutoScrollToSelectedItem = false;
            context.BeginQueueReorder();
        }
    }

    private void CompleteReorder(object? sender, RoutedEventArgs e)
    {
        var context = reorderContext;
        reorderContext = null;
        if (context != null)
        {
            try
            {
                if (!context.CompleteQueueReorder())
                {
                    return;
                }

                // Settle the new row positions before automatic scrolling can
                // anchor to a selected container's position from before the drop.
                AssociatedObject!.UpdateLayout();
            }
            finally
            {
                AssociatedObject!.AutoScrollToSelectedItem = autoScrollBeforeReorder;
            }
        }
    }
}
