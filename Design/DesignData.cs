using System;
using Tsukasa.Models;
using Tsukasa.ViewModels;
using Avalonia;
using Avalonia.Media;
using AvaloniaDesign = Avalonia.Controls.Design;

namespace Tsukasa.Design;

/// <summary>Local sample data shared by the XAML previews; never created at runtime.</summary>
public static class DesignData
{
    private static readonly Lazy<SamplePages> samples = new(CreateSamples);

    public static PresentationContext? Presentation => AvaloniaDesign.IsDesignMode ? samples.Value.Presentation : null;

    public static VideoPageViewModel? VideoPage => AvaloniaDesign.IsDesignMode ? samples.Value.VideoPage : null;

    public static TransitionPageViewModel? TransitionPage => AvaloniaDesign.IsDesignMode ? samples.Value.TransitionPage : null;

    public static QueueSetupPageViewModel? QueueSetupPage => AvaloniaDesign.IsDesignMode ? samples.Value.QueueSetupPage : null;

    private static SamplePages CreateSamples()
    {
        var presentation = new PresentationContext();
        var first = CreateVideo(154587, 1, "Frieren: Beyond Journey's End", "#526E86");
        var second = CreateVideo(101921, 3, "Kaguya-sama: Love Is War", "#9B526B");
        var third = CreateVideo(98707, 2, "Land of the Lustrous", "#478C85");
        presentation.Queue.AddVideo(first);
        presentation.Queue.AddVideo(second);
        presentation.Queue.AddVideo(third);
        presentation.ShowContent(second);

        var videoPage = (VideoPageViewModel)presentation.CurrentPage;
        videoPage.Position = TimeSpan.FromMinutes(8).TotalSeconds;
        videoPage.IsPaused = true;
        videoPage.CanSeek = true;
        presentation.UpdateSchedule();

        return new SamplePages(presentation, videoPage,
            new TransitionPageViewModel(presentation, second.Transition),
            new QueueSetupPageViewModel(presentation));
    }

    private static Video CreateVideo(int id, int episode, string title, string color)
    {
        // DrawingImage keeps artwork available offline without loading media or image files.
        var cover = CreateArtwork(color, 180, 260);
        var banner = CreateArtwork(color, 640, 180);
        return new Video(id, episode, title, TimeSpan.FromMinutes(24), cover, banner);
    }

    private static DrawingImage CreateArtwork(string color, double width, double height)
    {
        return new DrawingImage
        {
            Drawing = new DrawingGroup
            {
                Children =
                {
                    new GeometryDrawing
                    {
                        Brush = Brush.Parse(color),
                        Geometry = new RectangleGeometry(new Rect(0, 0, width, height))
                    },
                    new GeometryDrawing
                    {
                        Brush = Brush.Parse("#F4D9A0"),
                        Geometry = new EllipseGeometry(new Rect(width * 0.5, height * 0.15, width * 0.3, height * 0.3))
                    },
                    new GeometryDrawing
                    {
                        Brush = Brush.Parse("#273548"),
                        Geometry = new RectangleGeometry(new Rect(0, height * 0.65, width, height * 0.35))
                    }
                }
            }
        };
    }

    private sealed record SamplePages(PresentationContext Presentation, VideoPageViewModel VideoPage,
        TransitionPageViewModel TransitionPage, QueueSetupPageViewModel QueueSetupPage);
}
