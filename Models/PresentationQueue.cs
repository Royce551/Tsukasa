using System;
using System.Collections.ObjectModel;

namespace Akane.Models;

/// <summary>A presentation queue whose first entry is always its setup page.</summary>
public sealed class PresentationQueue : ObservableCollection<PresentationContent>
{
    public PresentationQueue()
    {
        base.InsertItem(0, Setup);
    }

    public QueueSetup Setup { get; } = new();

    public void AddVideo(Video video)
    {
        Add(video.Transition);
        Add(video);
    }

    protected override void InsertItem(int index, PresentationContent item)
    {
        if (index == 0 || item is QueueSetup)
        {
            throw new InvalidOperationException("Queue setup must remain the first and only setup entry.");
        }

        base.InsertItem(index, item);
    }

    protected override void RemoveItem(int index)
    {
        if (index == 0)
        {
            throw new InvalidOperationException("Queue setup cannot be removed.");
        }

        var video = this[index] as Video;
        base.RemoveItem(index);
        if (video != null && index > 1 && ReferenceEquals(this[index - 1], video.Transition))
        {
            base.RemoveItem(index - 1);
        }
    }

    protected override void SetItem(int index, PresentationContent item)
    {
        if (index == 0 || item is QueueSetup)
        {
            throw new InvalidOperationException("Queue setup must remain the first and only setup entry.");
        }

        base.SetItem(index, item);
    }

    protected override void MoveItem(int oldIndex, int newIndex)
    {
        if (oldIndex == 0 && newIndex == 0)
        {
            return;
        }

        if (oldIndex == 0 || newIndex == 0)
        {
            throw new InvalidOperationException("Queue setup must remain at the start of the queue.");
        }

        base.MoveItem(oldIndex, newIndex);
    }

    protected override void ClearItems()
    {
        // Clearing/importing removes playback entries while keeping setup in the
        // collection throughout notifications, including selection changes in the UI.
        for (var index = Count - 1; index > 0; index--)
        {
            base.RemoveItem(index);
        }
    }
}
