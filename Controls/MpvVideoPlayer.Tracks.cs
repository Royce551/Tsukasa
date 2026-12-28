using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia.Threading;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;
using Tsukasa.Models;
using Tsukasa.Services;

namespace Tsukasa.Controls;

public partial class MpvVideoPlayer
{
    private int trackRefreshPending;

    private void OnTracksChanged(object? sender, EventArgs e)
    {
        // MPV can report several selection and reconfiguration events for one change.
        // Read the full track list once when the UI processes the pending notifications.
        if (Interlocked.Exchange(ref trackRefreshPending, 1) == 0)
        {
            Dispatcher.UIThread.Post(RefreshPendingTracks);
        }
    }

    private void RefreshPendingTracks()
    {
        Interlocked.Exchange(ref trackRefreshPending, 0);
        if (HasMedia && MpvContext is { } context)
        {
            RefreshTracks(context);
        }
    }

    private void RefreshTracks(MpvContext context)
    {
        List<MpvTrack> tracks;
        try
        {
            tracks = MpvTrackReader.Read(context);
        }
        catch (MpvException error) when (error.Code == (int)MpvError.PropertyUnavailable)
        {
            return;
        }
        catch (MpvException error)
        {
            Status = error.Message;
            return;
        }

        // Publish MPV's actual selections, including automatic choices made at load.
        // Binding feedback during this update must not issue new MPV track commands.
        updatingTrackSelection = true;
        try
        {
            Tracks = tracks;
            SetCurrentValue(VideoTrackIdProperty, FindSelectedTrackId(tracks, "Video"));
            SetCurrentValue(AudioTrackIdProperty, FindSelectedTrackId(tracks, "Audio"));
            // Both subtitle tracks are marked selected in track-list. Read their slots
            // directly so the secondary track cannot replace the primary selection.
            SetCurrentValue(SubtitleTrackIdProperty, context.SubId.Get() ?? SubtitlesOff);
            SetCurrentValue(SecondarySubtitleTrackIdProperty, context.SubIdSecondary.Get() ?? SubtitlesOff);
        }
        finally
        {
            updatingTrackSelection = false;
        }
    }

    private static int? FindSelectedTrackId(List<MpvTrack> tracks, string type)
    {
        return tracks.Find(track => track.Type == type && track.IsSelected)?.Id;
    }

    private void ApplyVideoTrack(MpvContext context)
    {
        if (VideoTrackId is int id)
        {
            context.VideoId.Set(id);
        }
        else
        {
            context.VideoId.SetAuto();
        }
    }

    private void ApplyAudioTrack(MpvContext context)
    {
        if (AudioTrackId is int id)
        {
            context.AudioId.Set(id);
        }
        else
        {
            context.AudioId.SetAuto();
        }
    }

    private void ApplySubtitleTrack(MpvContext context)
    {
        if (SubtitleTrackId == SubtitlesOff)
        {
            context.SubId.SetNo();
        }
        else if (SubtitleTrackId is int id)
        {
            context.SubId.Set(id);
        }
        else
        {
            context.SubId.SetAuto();
        }
    }

    private void ApplySecondarySubtitleTrack(MpvContext context)
    {
        if (SecondarySubtitleTrackId == SubtitlesOff)
        {
            context.SubIdSecondary.SetNo();
        }
        else if (SecondarySubtitleTrackId is int id)
        {
            context.SubIdSecondary.Set(id);
        }
        else
        {
            context.SubIdSecondary.SetAuto();
        }
    }

    private void LoadExternalSubtitles(MpvContext context)
    {
        foreach (var path in ExternalSubtitleFiles)
        {
            if (loadedSubtitleFiles.Contains(path))
            {
                continue;
            }

            // IDs are assigned in the same order as the silent metadata probe.
            context.SubAdd(path, LoadOption.Auto, Path.GetFileName(path)).Invoke();
            loadedSubtitleFiles.Add(path);
        }
    }
}
