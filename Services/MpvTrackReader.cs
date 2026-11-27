using System.Collections.Generic;
using Tsukasa.Controls;
using HanumanInstitute.LibMpv;

namespace Tsukasa.Services;

internal static class MpvTrackReader
{
    public static List<MpvTrack> Read(MpvContext context)
    {
        var tracks = new List<MpvTrack>();
        var count = context.TrackListCount.Get();
        for (var index = 0; index < count; index++)
        {
            var type = context.TrackListType[index].Get();
            var kind = type switch
            {
                "audio" => "Audio",
                "video" => "Video",
                "sub" => "Subtitle",
                _ => null
            };
            if (kind == null)
            {
                continue;
            }

            var id = context.TrackListId[index].Get();
            if (id is not int trackId)
            {
                continue;
            }

            var title = context.GetPropertyString($"track-list/{index}/title");
            var language = context.TrackListLanguage[index].Get();
            var label = title ?? language;
            var name = string.IsNullOrWhiteSpace(label) ? $"{kind} {trackId}" : $"{kind} {trackId} - {label}";
            var isSelected = context.TrackListIsSelected[index].Get() == true;
            tracks.Add(new MpvTrack(trackId, kind, name, isSelected));
        }

        return tracks;
    }
}
