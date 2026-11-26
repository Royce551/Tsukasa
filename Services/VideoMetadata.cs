using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Akane.Models;
using Avalonia.Media;
using HanumanInstitute.LibMpv;

namespace Akane.Services;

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

            await context.LoadFile(fullPath).InvokeAsync();
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            var duration = context.Duration.Get();
            if (duration is not double seconds || !double.IsFinite(seconds) || seconds < 0)
            {
                throw new InvalidDataException("The video file has no readable duration.");
            }

            return new Video(fullPath, title ?? Path.GetFileNameWithoutExtension(fullPath),
                TimeSpan.FromSeconds(seconds), coverImage, MpvTrackReader.Read(context));
        }, cancellationToken);
    }
}
