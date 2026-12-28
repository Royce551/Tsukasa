using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Tsukasa.Models;

namespace Tsukasa.Services;

internal sealed class AniPointImporter(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AniPointImport> ReadAsync(Stream stream,
        CancellationToken cancellationToken = default)
    {
        var document = await JsonSerializer.DeserializeAsync<ImportDocument>(stream, jsonOptions, cancellationToken);
        if (document?.ExportShows == null)
        {
            throw new InvalidDataException("The AniPoint file must contain an exportShows array.");
        }

        // Validate every episode before making network requests or changing the queue.
        var entries = new List<(int ShowId, IReadOnlyList<int> Episodes)>();
        foreach (var show in document.ExportShows)
        {
            if (show == null || show.Id <= 0)
            {
                throw new InvalidDataException("Every exported show must have a positive AniList ID.");
            }

            entries.Add((show.Id, ParseEpisodes(show.Episode)));
        }

        var videos = await GetVideosAsync(entries, cancellationToken);
        var queue = new List<PresentationContent>();
        foreach (var video in videos)
        {
            queue.Add(video.Transition);
            queue.Add(video);
        }

        return new AniPointImport(document.Title, document.Number, queue);
    }

    public async Task<Video> GetShowAsync(int id, CancellationToken cancellationToken = default)
    {
        var videos = await GetVideosAsync([(id, [1])], cancellationToken);
        return videos.Single();
    }

    private async Task<List<Video>> GetVideosAsync(
        IReadOnlyList<(int ShowId, IReadOnlyList<int> Episodes)> entries, CancellationToken cancellationToken)
    {
        var aniList = new AniListClient(httpClient);
        var shows = await aniList.GetShowsAsync(entries.Select(entry => entry.ShowId), cancellationToken);
        var artwork = new Dictionary<int, ShowArtwork>();
        var videos = new List<Video>();
        try
        {
            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var show = shows[entry.ShowId];
                if (!artwork.TryGetValue(show.Id, out var images))
                {
                    images = new ShowArtwork();
                    artwork.Add(show.Id, images);
                    images.Cover = await aniList.DownloadImageAsync(show.CoverImage?.Large, cancellationToken);
                    images.Banner = await aniList.DownloadImageAsync(show.BannerImage, cancellationToken);
                }

                // AniList's duration is a typical episode length in minutes, not a file measurement.
                // Missing durations remain zero (unknown) and are still marked as estimates.
                var duration = show.Duration is > 0 ? TimeSpan.FromMinutes(show.Duration.Value) : TimeSpan.Zero;
                foreach (var episode in entry.Episodes)
                {
                    var video = new Video(show.Id, episode, show.DisplayTitle, duration, images.Cover, images.Banner);
                    videos.Add(video);
                }
            }

            return videos;
        }
        catch
        {
            // These images have not been handed to the queue yet.
            foreach (var images in artwork.Values)
            {
                images.Cover?.Dispose();
                images.Banner?.Dispose();
            }

            throw;
        }
    }

    internal static IReadOnlyList<int> ParseEpisodes(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidDataException("Each exported show must specify an episode number, list, or range.");
        }

        var episodes = new List<int>();
        foreach (var part in text.Split(','))
        {
            var bounds = part.Split('-');
            if (bounds.Length > 2 || !TryParseEpisode(bounds[0], out var first))
            {
                throw new InvalidDataException($"Invalid episode selection: '{text}'.");
            }

            var last = first;
            if (bounds.Length == 2 && (!TryParseEpisode(bounds[1], out last) || last < first))
            {
                throw new InvalidDataException($"Invalid episode range: '{part.Trim()}'.");
            }

            for (long episode = first; episode <= last; episode++)
            {
                episodes.Add((int)episode);
            }
        }

        return episodes;
    }

    private static bool TryParseEpisode(string text, out int episode)
    {
        return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out episode) && episode > 0;
    }

    private sealed record ImportDocument(string? Title, int? Number, ExportShow?[]? ExportShows);
    private sealed record ExportShow(int Id, JsonElement Episode);

    private sealed class ShowArtwork
    {
        public Avalonia.Media.Imaging.Bitmap? Cover { get; set; }
        public Avalonia.Media.Imaging.Bitmap? Banner { get; set; }
    }
}

internal sealed record AniPointImport(string? Title, int? Number, IReadOnlyList<PresentationContent> Content);
