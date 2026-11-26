using System;

namespace Akane.Models;

public sealed class Transition : PresentationContent
{
    public Transition() : base(TimeSpan.FromSeconds(5))
    {
    }
}
