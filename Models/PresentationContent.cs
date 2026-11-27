using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Tsukasa.Models;

public abstract class PresentationContent : ObservableObject
{
    private TimeSpan duration;
    private DateTimeOffset? expectedStartTime;
    private DateTimeOffset? expectedEndTime;
    private bool isScheduleEstimated;

    protected PresentationContent(TimeSpan duration)
    {
        Duration = duration;
    }

    public TimeSpan Duration
    {
        get => duration;
        protected set => SetProperty(ref duration, value);
    }

    public DateTimeOffset? ExpectedStartTime => expectedStartTime;

    public DateTimeOffset? ExpectedEndTime => expectedEndTime;

    public bool IsScheduleEstimated => isScheduleEstimated;

    public string ScheduleText
    {
        get
        {
            if (ExpectedStartTime is not { } start || ExpectedEndTime is not { } end)
            {
                return string.Empty;
            }

            return $"{start.ToString("t", CultureInfo.CurrentCulture)} - {end.ToString("t", CultureInfo.CurrentCulture)}";
        }
    }

    internal void UpdateSchedule(DateTimeOffset? start, DateTimeOffset? end, bool isEstimated)
    {
        var changed = SetProperty(ref expectedStartTime, start, nameof(ExpectedStartTime));
        changed |= SetProperty(ref expectedEndTime, end, nameof(ExpectedEndTime));
        changed |= SetProperty(ref isScheduleEstimated, isEstimated, nameof(IsScheduleEstimated));
        if (changed)
        {
            OnPropertyChanged(nameof(ScheduleText));
        }
    }
}
