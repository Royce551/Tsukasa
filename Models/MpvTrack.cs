namespace Tsukasa.Models;

public sealed record MpvTrack(int Id, string Type, string Label, bool IsSelected)
{
    public const int SubtitlesOff = 0;
}
