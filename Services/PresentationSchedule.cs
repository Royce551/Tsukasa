using System;
using Tsukasa.Models;
using Tsukasa.ViewModels;

namespace Tsukasa.Services;

internal static class PresentationSchedule
{
    public static (DateTimeOffset? Finish, bool IsEstimated) Calculate(PresentationQueue queue,
        PresentationContent? currentContent, ViewModelBase currentPage, DateTimeOffset now)
    {
        var currentIndex = currentContent == null ? -1 : queue.IndexOf(currentContent);
        var cursor = now;
        var isEstimated = false;
        for (var index = 0; index < queue.Count; index++)
        {
            var content = queue[index];
            if (content is QueueSetup || index < currentIndex)
            {
                // Earlier entries no longer contribute to the remaining playback schedule.
                content.UpdateSchedule(null, null, false);
                continue;
            }

            var start = cursor;
            var seconds = content.Duration.TotalSeconds;
            if (content is Video video)
            {
                var position = 0d;
                if (index == currentIndex && currentPage is VideoPageViewModel page)
                {
                    seconds = page.Duration ?? seconds;
                    position = Math.Clamp(page.Position, 0, seconds);
                }

                var speed = video.Settings.PlaybackSpeed;
                cursor += TimeSpan.FromSeconds((seconds - position) / speed);
                start -= TimeSpan.FromSeconds(position / speed);
                isEstimated |= video.IsDurationEstimated;
            }
            else
            {
                if (index == currentIndex && currentPage is TransitionPageViewModel transition)
                {
                    start = transition.StartedAt;
                }

                cursor = start + content.Duration;
                if (cursor < now)
                {
                    cursor = now;
                }
            }

            // An estimated length also makes all subsequent queue times estimates.
            content.UpdateSchedule(start, cursor, isEstimated);
        }

        return (queue.Count == 1 ? null : cursor, isEstimated);
    }
}
