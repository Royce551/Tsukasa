using System;
using System.Collections.Generic;
using Akane.Controls;
using Avalonia.Media;

namespace Akane.Models;

/// <summary>A queue entry whose duration is read from the media file before insertion.</summary>
public sealed class Video : PresentationContent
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

    public IReadOnlyList<MpvTrack> Tracks { get; }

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
}
