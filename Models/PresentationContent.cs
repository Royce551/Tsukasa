using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akane.Models;

public abstract class PresentationContent : ObservableObject
{
    private TimeSpan _duration;
    private DateTimeOffset? _expectedStartTime;
    private DateTimeOffset? _expectedEndTime;
    private bool _isScheduleEstimated;

    protected PresentationContent(TimeSpan duration)
    {
        Duration = duration;
    }

    public TimeSpan Duration
    {
        get => _duration;
        protected set => SetProperty(ref _duration, value);
    }

    public DateTimeOffset? ExpectedStartTime => _expectedStartTime;

    public DateTimeOffset? ExpectedEndTime => _expectedEndTime;

    public bool IsScheduleEstimated => _isScheduleEstimated;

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
        var changed = SetProperty(ref _expectedStartTime, start, nameof(ExpectedStartTime));
        changed |= SetProperty(ref _expectedEndTime, end, nameof(ExpectedEndTime));
        changed |= SetProperty(ref _isScheduleEstimated, isEstimated, nameof(IsScheduleEstimated));
        if (changed)
        {
            OnPropertyChanged(nameof(ScheduleText));
        }
    }
}
