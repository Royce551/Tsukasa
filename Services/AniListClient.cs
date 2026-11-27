using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace Tsukasa.Services;

internal sealed class AniListClient(HttpClient httpClient)
{
    private static readonly JsonSerializerOptions jsonOptions = new(JsonSerializerDefaults.Web);

    private const string mediaQuery = """
        query ($ids: [Int]) {
          Page(page: 1, perPage: 50) {
            media(id_in: $ids, type: ANIME) {
              id
              title { english romaji native }
              coverImage { large }
              bannerImage
              duration
            }
          }
        }
        """;

    public async Task<IReadOnlyDictionary<int, AniListShow>> GetShowsAsync(IEnumerable<int> ids,
        CancellationToken cancellationToken)
    {
        var shows = new Dictionary<int, AniListShow>();
        // AniList pages contain at most 50 results. Query each unique show only once.
        foreach (var batch in ids.Distinct().Chunk(50))
        {
            using var response = await httpClient.PostAsJsonAsync("https://graphql.anilist.co",
                new { query = mediaQuery, variables = new { ids = batch } }, cancellationToken);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<QueryResponse>(jsonOptions, cancellationToken);
            if (result?.Errors is { Length: > 0 } errors)
            {
                throw new InvalidDataException($"AniList lookup failed: {string.Join("; ", errors.Select(error => error.Message))}");
            }

            if (result?.Data?.Page?.Media is not { } media)
            {
                throw new InvalidDataException("AniList did not return show metadata.");
            }

            foreach (var show in media)
            {
                shows.Add(show.Id, show);
            }

            foreach (var id in batch)
            {
                if (!shows.ContainsKey(id))
                {
                    throw new InvalidDataException($"AniList could not find anime ID {id}.");
                }
            }
        }

        return shows;
    }

    public async Task<Bitmap?> DownloadImageAsync(string? url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        using var stream = await httpClient.GetStreamAsync(url, cancellationToken);
        using var imageData = new MemoryStream();
        await stream.CopyToAsync(imageData, cancellationToken);
        imageData.Position = 0;
        return new Bitmap(imageData);
    }

    private sealed record QueryResponse(QueryData? Data, QueryError[]? Errors);
    private sealed record QueryError(string Message);
    private sealed record QueryData(MediaPage? Page);
    private sealed record MediaPage(AniListShow[]? Media);
}

internal sealed record AniListShow(int Id, AniListTitle? Title, AniListCover? CoverImage,
    string? BannerImage, int? Duration)
{
    public string DisplayTitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title?.English))
            {
                return Title.English;
            }

            if (!string.IsNullOrWhiteSpace(Title?.Romaji))
            {
                return Title.Romaji;
            }

            if (!string.IsNullOrWhiteSpace(Title?.Native))
            {
                return Title.Native;
            }

            throw new InvalidDataException($"AniList did not return a title for anime ID {Id}.");
        }
    }
}

internal sealed record AniListTitle(string? English, string? Romaji, string? Native);
internal sealed record AniListCover(string? Large);
