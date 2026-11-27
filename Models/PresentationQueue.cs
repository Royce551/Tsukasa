using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace Tsukasa.Models;

/// <summary>A presentation queue whose first entry is always its setup page.</summary>
public sealed class PresentationQueue : ObservableCollection<PresentationContent>
{
    private bool isReordering;
    public PresentationQueue()
    {
        base.InsertItem(0, Setup);
    }

    public QueueSetup Setup { get; } = new();

    internal void BeginReorder() => isReordering = true;

    internal void CompleteReorder()
    {
        try
        {
            // The drag behavior moves just the video. Restore its transition
            // without changing the video order chosen by the user.
            foreach (var video in this.OfType<Video>().ToArray())
            {
                var videoIndex = IndexOf(video);
                var transitionIndex = IndexOf(video.Transition);
                var destination = transitionIndex < videoIndex ? videoIndex - 1 : videoIndex;
                if (transitionIndex != destination)
                {
                    base.MoveItem(transitionIndex, destination);
                }
            }
        }
        finally
        {
            isReordering = false;
        }
    }

    public void AddVideo(Video video)
    {
        Add(video.Transition);
        Add(video);
    }

    public void MoveVideo(Video video, Video target, bool insertAfter)
    {
        var sourceIndex = IndexOf(video.Transition);
        var targetIndex = IndexOf(target.Transition);
        if (sourceIndex < 1 || targetIndex < 1 || video == target)
        {
            return;
        }

        var destinationIndex = targetIndex + (insertAfter ? 2 : 0);
        if (destinationIndex > sourceIndex)
        {
            destinationIndex -= 2;
        }

        // Use moves rather than removal, which would delete the associated transition.
        // Move the transition first, then put its video immediately after it.
        if (destinationIndex > sourceIndex)
        {
            base.MoveItem(sourceIndex, destinationIndex + 1);
            base.MoveItem(sourceIndex, destinationIndex + 1);
        }
        else if (destinationIndex < sourceIndex)
        {
            base.MoveItem(sourceIndex, destinationIndex);
            base.MoveItem(sourceIndex + 1, destinationIndex + 1);
        }
    }

    protected override void InsertItem(int index, PresentationContent item)
    {
        if (isReordering && item is Video)
        {
            index = Math.Max(1, index);
        }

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
        if (!isReordering && video != null && index > 1 && ReferenceEquals(this[index - 1], video.Transition))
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

        var video = this[oldIndex] is Transition transition ? transition.Video : (Video)this[oldIndex];
        var target = this[newIndex] is Transition targetTransition ? targetTransition.Video : (Video)this[newIndex];
        MoveVideo(video, target, newIndex > oldIndex);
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
