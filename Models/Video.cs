using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tsukasa.Services;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Tsukasa.Models;

/// <summary>A video queue entry, optionally awaiting a media file after import.</summary>
public sealed partial class Video : PresentationContent
{
    private IImage? coverImage;
    private IImage? bannerImage;

    internal Video(string? filePath, string title, TimeSpan duration, IImage? coverImage,
        IReadOnlyList<MpvTrack> tracks)
        : base(duration)
    {
        FilePath = filePath;
        Title = title;
        this.coverImage = coverImage;
        Tracks = tracks;
        Transition = new Transition(this);
    }

    internal Video(int aniListId, int episodeNumber, string title, TimeSpan estimatedDuration,
        IImage? coverImage, IImage? bannerImage)
        : this(null, title, estimatedDuration, coverImage, Array.Empty<MpvTrack>())
    {
        AniListId = aniListId;
        EpisodeNumber = episodeNumber;
        IsDurationEstimated = true;
        this.bannerImage = bannerImage;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileName))]
    [NotifyPropertyChangedFor(nameof(HasVideoFile))]
    public partial string? FilePath { get; private set; }

    public string? FileName => Path.GetFileName(FilePath);

    public bool HasVideoFile => !string.IsNullOrWhiteSpace(FilePath);

    [ObservableProperty]
    public partial bool IsImportingFile { get; private set; }

    public int? AniListId { get; }

    public int? EpisodeNumber { get; }

    /// <summary>True for imported durations, including zero when AniList has no estimate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DurationText))]
    public partial bool IsDurationEstimated { get; private set; }

    public string DurationText
    {
        get
        {
            if (Duration == TimeSpan.Zero)
            {
                return "Duration unknown";
            }

            var amount = Duration.TotalMinutes;
            var unit = amount == 1 ? "minute" : "minutes";
            if (amount < 1)
            {
                amount = Duration.TotalSeconds;
                unit = amount == 1 ? "second" : "seconds";
            }

            var text = $"{amount.ToString("0.#", CultureInfo.CurrentCulture)} {unit}";
            return IsDurationEstimated ? $"{text} (estimated)" : text;
        }
    }

    public VideoSettings Settings { get; } = new();

    public Transition Transition { get; }

    /// <summary>Raised on the UI thread when playback finishes naturally, excluding stops and errors.</summary>
    public event EventHandler? PlaybackFinished;

    internal void NotifyPlaybackFinished()
    {
        PlaybackFinished?.Invoke(this, EventArgs.Empty);
    }

    [ObservableProperty]
    public partial string Title { get; set; }

    public IImage? CoverImage
    {
        get => coverImage;
        set => SetProperty(ref coverImage, value);
    }

    public IImage? BannerImage
    {
        get => bannerImage;
        set => SetProperty(ref bannerImage, value);
    }

    public async Task AssignFileAsync(string path, CancellationToken cancellationToken = default)
    {
        if (IsImportingFile)
        {
            throw new InvalidOperationException("A video file is already being imported for this entry.");
        }

        IsImportingFile = true;
        try
        {
            var metadata = await VideoMetadata.ReadAsync(path, cancellationToken);
            if (!metadata.Tracks.Any(track => track.Type == "Video"))
            {
                throw new InvalidDataException("The selected file does not contain a video track.");
            }

            // Commit only after probing succeeds. Track IDs and external subtitles
            // belong to the previous file, while the show's title and artwork stay intact.
            Settings.VideoTrackId = null;
            Settings.AudioTrackId = null;
            Settings.SubtitleTrackId = null;
            Settings.SecondarySubtitleTrackId = MpvTrack.SubtitlesOff;
            Settings.ExternalSubtitleFiles = Array.Empty<string>();
            Tracks = metadata.Tracks;
            Duration = metadata.Duration;
            IsDurationEstimated = false;
            OnPropertyChanged(nameof(DurationText));
            // Publish the source last so the player loads with the new metadata and settings.
            FilePath = metadata.FilePath;
        }
        finally
        {
            IsImportingFile = false;
        }
    }

    [RelayCommand]
    public async Task AddSubtitleFileAsync(string path)
    {
        if (FilePath == null)
        {
            throw new InvalidOperationException("Assign a video file before adding subtitles.");
        }

        if (Settings.ExternalSubtitleFiles.Contains(path))
        {
            return;
        }

        if (IsImportingFile)
        {
            throw new InvalidOperationException("Wait for the current file import to finish.");
        }

        IsImportingFile = true;
        try
        {
            var files = Settings.ExternalSubtitleFiles.Append(path).ToArray();
            var result = await VideoMetadata.ReadSubtitleTracksAsync(FilePath, files);
            // Prepare choices first so a bound selector can retain the imported track's ID.
            Tracks = result.Tracks;
            Settings.ExternalSubtitleFiles = files;
            Settings.SubtitleTrackId = result.SelectedSubtitleId;
        }
        finally
        {
            IsImportingFile = false;
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<MpvTrack> Tracks { get; internal set; } = Array.Empty<MpvTrack>();

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> VideoTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic") };

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> AudioTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic") };

    [ObservableProperty]
    public partial IReadOnlyList<TrackChoice> SubtitleTracks { get; private set; } =
        new[] { new TrackChoice(null, "Automatic"), new TrackChoice(MpvTrack.SubtitlesOff, "Off") };

    partial void OnTracksChanged(IReadOnlyList<MpvTrack> value)
    {
        // MPV reports reconfiguration after a selection. Preserve ItemsSource when only
        // IsSelected changed so selection is not cleared and written back to MPV.
        var videoTracks = GetTrackChoices("Video");
        var audioTracks = GetTrackChoices("Audio");
        var subtitleTracks = GetTrackChoices("Subtitle");
        if (!VideoTracks.SequenceEqual(videoTracks))
        {
            VideoTracks = videoTracks;
        }

        if (!AudioTracks.SequenceEqual(audioTracks))
        {
            AudioTracks = audioTracks;
        }

        if (!SubtitleTracks.SequenceEqual(subtitleTracks))
        {
            SubtitleTracks = subtitleTracks;
        }
    }

    private IReadOnlyList<TrackChoice> GetTrackChoices(string type)
    {
        var choices = new List<TrackChoice> { new(null, "Automatic") };
        if (type == "Subtitle")
        {
            choices.Add(new TrackChoice(MpvTrack.SubtitlesOff, "Off"));
        }

        choices.AddRange(Tracks.Where(track => track.Type == type)
            .Select(track => new TrackChoice(track.Id, track.Label)));
        return choices;
    }
}
