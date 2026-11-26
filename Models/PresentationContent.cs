using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akane.Models;

public abstract class PresentationContent : ObservableObject
{
    protected PresentationContent(TimeSpan duration)
    {
        Duration = duration;
    }

    public TimeSpan Duration { get; }
}
