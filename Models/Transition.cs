using System;

namespace Tsukasa.Models;

public sealed class Transition : PresentationContent
{
    public Transition(Video video) : base(TimeSpan.FromSeconds(5))
    {
        Video = video;
    }

    public Video Video { get; }
}
