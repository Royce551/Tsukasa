using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Akane.Controls;
using Akane.Services;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Akane.Models;

/// <summary>A queue entry whose duration is read from the media file before insertion.</summary>
public sealed partial class Video : PresentationContent
{
    private string _title;
    private IImage? _coverImage;

    internal Video(string filePath, string title, TimeSpan duration, IImage? coverImage,
        IReadOnlyList<MpvTrack> tracks)
        : base(duration)
    {
        FilePath = filePath;
        _title = title;
        _coverImage = coverImage;
        Tracks = tracks;
    }

    public string FilePath { get; }

    public VideoSettings Settings { get; } = new();

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public IImage? CoverImage
    {
        get => _coverImage;
        set => SetProperty(ref _coverImage, value);
    }

    [RelayCommand]
    public async Task AddSubtitleFileAsync(string path)
    {
        if (Settings.ExternalSubtitleFiles.Contains(path))
        {
            return;
        }

        var files = Settings.ExternalSubtitleFiles.Append(path).ToArray();
        var result = await VideoMetadata.ReadSubtitleTracksAsync(FilePath, files);
        // Prepare choices first so a bound selector can retain the imported track's ID.
        Tracks = result.Tracks;
        Settings.ExternalSubtitleFiles = files;
        Settings.SubtitleTrackId = result.SelectedSubtitleId;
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
        new[] { new TrackChoice(null, "Automatic"), new TrackChoice(MpvVideoPlayer.SubtitlesOff, "Off") };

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
            choices.Add(new TrackChoice(MpvVideoPlayer.SubtitlesOff, "Off"));
        }

        choices.AddRange(Tracks.Where(track => track.Type == type)
            .Select(track => new TrackChoice(track.Id, track.Label)));
        return choices;
    }
}
