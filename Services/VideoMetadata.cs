using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Tsukasa.Controls;
using Tsukasa.Models;
using Avalonia.Media;
using HanumanInstitute.LibMpv;

namespace Tsukasa.Services;

internal static class VideoMetadata
{
    public static Task<Video> ReadAsync(string filePath, string? title, IImage? coverImage,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("The video file could not be found.", fullPath);
        }

        // Metadata has a separate, silent MPV core so queue edits never interrupt playback.
        return Task.Run(async () =>
        {
            using var context = new MpvContext();
            await LoadMediaAsync(context, fullPath, cancellationToken);
            var duration = context.Duration.Get();
            if (duration is not double seconds || !double.IsFinite(seconds) || seconds < 0)
            {
                throw new InvalidDataException("The video file has no readable duration.");
            }

            return new Video(fullPath, title ?? Path.GetFileNameWithoutExtension(fullPath),
                TimeSpan.FromSeconds(seconds), coverImage, MpvTrackReader.Read(context));
        }, cancellationToken);
    }

    public static Task<(IReadOnlyList<MpvTrack> Tracks, int? SelectedSubtitleId)> ReadSubtitleTracksAsync(
        string filePath, IReadOnlyList<string> subtitleFiles)
    {
        return Task.Run(async () =>
        {
            using var context = new MpvContext();
            await LoadMediaAsync(context, filePath, CancellationToken.None);
            foreach (var subtitleFile in subtitleFiles)
            {
                context.SubAdd(subtitleFile, LoadOption.Select, Path.GetFileName(subtitleFile)).Invoke();
            }

            IReadOnlyList<MpvTrack> tracks = MpvTrackReader.Read(context);
            return (tracks, context.SubId.Get());
        });
    }

    private static async Task LoadMediaAsync(MpvContext context, string filePath, CancellationToken cancellationToken)
    {
        context.SetPropertyString("vo", "null");
        context.SetPropertyString("ao", "null");
        context.Pause.Set(true);

        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        context.FileLoaded += (_, _) => loaded.TrySetResult();
        context.EndFile += (_, args) =>
        {
            if (args.Error < 0)
            {
                loaded.TrySetException(new MpvException(context.ErrorString(args.Error), args.Error));
            }
        };

        await context.LoadFile(filePath).InvokeAsync();
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }
}
