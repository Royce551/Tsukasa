using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Akane.Models;

/// <summary>A queue entry whose length is read from the media file before insertion.</summary>
public sealed class Video : ObservableObject
{
    private string _title;
    private IImage? _coverImage;

    internal Video(string filePath, string title, TimeSpan length, IImage? coverImage)
    {
        FilePath = filePath;
        _title = title;
        Length = length;
        _coverImage = coverImage;
    }

    public string FilePath { get; }
    public TimeSpan Length { get; }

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
