using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Tsukasa.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;

namespace Tsukasa.Controls;

public partial class MpvVideoPlayer : UserControl
{
    private readonly DispatcherTimer updateTimer;
    private MpvOpenGlView? renderer;
    private string? sourceToLoad;
    private long? currentEntryId;
    private long startedEntryId;
    private long renderStart;
    private bool updatingPosition;
    private bool updatingTrackSelection;
    private double? requestedSeek;
    private readonly HashSet<string> loadedSubtitleFiles = new();

    public MpvVideoPlayer()
    {
        InitializeComponent();

        updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        updateTimer.Tick += UpdatePlayback;
    }

    private void InitializeComponentState()
    {
        if (renderer == null || VideoHost.Children.Contains(renderer))
        {
            return;
        }

        // Reloading this control replaces VideoHost. Reattach the renderer and reload
        // the source because MPV stops playback when its OpenGL surface is detached.
        if (renderer.Parent is Panel previousHost)
        {
            previousHost.Children.Remove(renderer);
        }

        VideoHost.Children.Add(renderer);
        PrepareSource();
    }

    /// <summary>The renderer owns this context until detachment.</summary>
    public MpvContext? MpvContext => renderer?.MpvContext;

    /// <summary>Raised on the UI thread when the current media reaches its natural end.</summary>
    public event EventHandler? PlaybackFinished;

    public void Reload() => PrepareSource();

    /// <summary>Prepares the beginning of the source without starting playback.</summary>
    public void Preload()
    {
        SetCurrentValue(IsPausedProperty, true);
        SetCurrentValue(PositionProperty, 0d);
        if (!HasMedia && sourceToLoad == null && currentEntryId == null)
        {
            Reload();
        }
    }

    [RelayCommand]
    public void Play()
    {
        SetCurrentValue(IsPausedProperty, false);
        if (!HasMedia && sourceToLoad == null && currentEntryId == null)
        {
            Reload();
        }
    }

    [RelayCommand]
    public void Stop()
    {
        sourceToLoad = null;
        currentEntryId = null;
        updateTimer.Stop();
        ResetMediaState();
        Status = string.IsNullOrWhiteSpace(Source) ? null : "Playback stopped";
        RunPlaybackAction(context => context.Stop().Invoke());
    }

    [RelayCommand]
    public void TogglePause() => IsPaused = !IsPaused;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty)
        {
            PrepareSource();
        }
        else if (change.Property == PositionProperty)
        {
            if (!updatingPosition && CanSeek)
            {
                // Coalesce changes so a bound seek slider cannot flood MPV with exact seeks.
                requestedSeek = Position;
            }
        }
        else if (change.Property == IsPausedProperty)
        {
            RunPlaybackAction(context =>
            {
                // A retained player can be returning to the start of its video.
                // Apply that seek before resuming instead of waiting for the timer.
                if (!IsPaused && requestedSeek is { } seekPosition && CanSeek)
                {
                    requestedSeek = null;
                    context.Seek(seekPosition, SeekOption.Absolute | SeekOption.Exact).Invoke();
                }

                context.Pause.Set(IsPaused);
            });
        }
        else if (change.Property == VolumeProperty)
        {
            RunPlaybackAction(context => context.Volume.Set(Volume));
        }
        else if (change.Property == IsMutedProperty)
        {
            RunPlaybackAction(context => context.Mute.Set(IsMuted));
        }
        else if (change.Property == PlaybackSpeedProperty)
        {
            RunPlaybackAction(context => context.Speed.Set(PlaybackSpeed));
        }
        else if (change.Property == ExternalSubtitleFilesProperty && HasMedia)
        {
            RunPlaybackAction(context =>
            {
                LoadExternalSubtitles(context);
                ApplySubtitleTrack(context);
                ApplySecondarySubtitleTrack(context);
                RefreshTracks(context);
            });
        }
        else if (HasMedia && !updatingTrackSelection)
        {
            if (change.Property == VideoTrackIdProperty)
            {
                RunPlaybackAction(ApplyVideoTrack);
            }
            else if (change.Property == AudioTrackIdProperty)
            {
                RunPlaybackAction(ApplyAudioTrack);
            }
            else if (change.Property == SubtitleTrackIdProperty)
            {
                RunPlaybackAction(ApplySubtitleTrack);
            }
            else if (change.Property == SecondarySubtitleTrackIdProperty)
            {
                RunPlaybackAction(ApplySecondarySubtitleTrack);
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        PrepareSource();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        updateTimer.Stop();
        sourceToLoad = null;
        ResetMediaState();

        if (renderer is { } videoRenderer)
        {
            videoRenderer.RenderContextReady -= OnRenderContextReady;
            var context = videoRenderer.MpvContext;
            context.StartFile -= OnStartFile;
            context.FileLoaded -= OnFileLoaded;
            context.EndFile -= OnEndFile;
            context.AudioReconfig -= OnTracksChanged;
            context.VideoReconfig -= OnTracksChanged;
            context.TrackListCount.Changed -= OnTracksChanged;
            context.VideoId.Changed -= OnTracksChanged;
            context.AudioId.Changed -= OnTracksChanged;
            context.SubId.Changed -= OnTracksChanged;
            context.SubIdSecondary.Changed -= OnTracksChanged;
            renderer = null;

            // Detach first so Avalonia can free MPV's render context with the GL context current.
            VideoHost.Children.Remove(videoRenderer);
            videoRenderer.Dispose();
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void PrepareSource()
    {
        if (Avalonia.Controls.Design.IsDesignMode || !this.IsAttachedToVisualTree())
        {
            return;
        }

        ResetMediaState();
        currentEntryId = null;
        sourceToLoad = Source;
        if (string.IsNullOrWhiteSpace(sourceToLoad))
        {
            Stop();
            return;
        }

        try
        {
            EnsureRenderer();
            renderStart = Stopwatch.GetTimestamp();
            Status = "Loading media.";
            updateTimer.Start();
            LoadPendingSource();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException
                                      or BadImageFormatException or MpvException)
        {
            sourceToLoad = null;
            updateTimer.Stop();
            Status = $"Could not start MPV. {error.Message}";
        }
    }

    private void EnsureRenderer()
    {
        if (renderer != null)
        {
            return;
        }

        // Check the native loader before constructing OpenGlView, which creates an MPV core eagerly.
        MpvApi.ClientApiVersion();
        var videoRenderer = new MpvOpenGlView
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        var context = videoRenderer.MpvContext;
        // MPV's default render timing can block Avalonia's compositor for a video
        // frame interval. Let MPV schedule rendering without that blocking wait.
        context.SetPropertyDouble("video-timing-offset", 0);
        videoRenderer.RenderContextReady += OnRenderContextReady;
        context.StartFile += OnStartFile;
        context.FileLoaded += OnFileLoaded;
        context.EndFile += OnEndFile;
        context.AudioReconfig += OnTracksChanged;
        context.VideoReconfig += OnTracksChanged;
        context.TrackListCount.Changed += OnTracksChanged;
        context.VideoId.Changed += OnTracksChanged;
        context.AudioId.Changed += OnTracksChanged;
        context.SubId.Changed += OnTracksChanged;
        context.SubIdSecondary.Changed += OnTracksChanged;
        renderer = videoRenderer;
        VideoHost.Children.Add(videoRenderer);
        context.Volume.Set(Volume);
        context.Mute.Set(IsMuted);
        context.Speed.Set(PlaybackSpeed);
    }

    private void UpdatePlayback(object? sender, EventArgs e)
    {
        if (MpvContext is not { } context)
        {
            updateTimer.Stop();
            return;
        }

        try
        {
            if (sourceToLoad != null)
            {
                // This is only a watchdog. Media loading is driven by the render
                // context's readiness notification rather than this polling timer.
                if (IsEffectivelyVisible && Stopwatch.GetElapsedTime(renderStart) > TimeSpan.FromSeconds(5))
                {
                    sourceToLoad = null;
                    updateTimer.Stop();
                    Status = "MPV could not initialize OpenGL video on this device.";
                }

                return;
            }

            if (!HasMedia || context.IdleActive.Get() == true)
            {
                return;
            }

            if (requestedSeek is { } seekPosition)
            {
                requestedSeek = null;
                context.Seek(seekPosition, SeekOption.Absolute | SeekOption.Exact).Invoke();
                return;
            }

            UpdatePosition(context);
        }
        catch (MpvException error) when (error.Code == (int)MpvError.PropertyUnavailable)
        {
            // The file can end between the idle check and the individual property reads.
        }
        catch (MpvException error)
        {
            Status = error.Message;
            if (!HasMedia)
            {
                updateTimer.Stop();
            }
        }
    }

    private void OnRenderContextReady(object? sender, EventArgs e)
    {
        if (sender == renderer)
        {
            LoadPendingSource();
        }
    }

    private void LoadPendingSource()
    {
        if (renderer is not { IsRenderContextReady: true } videoRenderer || sourceToLoad is not { } source)
        {
            return;
        }

        sourceToLoad = null;
        try
        {
            var context = videoRenderer.MpvContext;
            context.Pause.Set(IsPaused);
            // Apply saved selections before loading so playback starts with the intended tracks.
            ApplyVideoTrack(context);
            ApplyAudioTrack(context);
            ApplySubtitleTrack(context);
            ApplySecondarySubtitleTrack(context);
            context.LoadFile(source).Invoke();
            // The ID correlates events across rapid source changes, even when the same file is reopened.
            currentEntryId = context.GetProperty<long>("playlist/0/id");
        }
        catch (MpvException error)
        {
            updateTimer.Stop();
            Status = $"Could not start MPV. {error.Message}";
        }
    }

    private void UpdatePosition(MpvContext context)
    {
        Duration = ReadDuration(context);
        CanSeek = context.Seekable.Get() == true;
        if (context.Seeking.Get() != true)
        {
            PublishPosition(context.TimePos.Get() ?? 0);
        }
    }

    private void PublishPosition(double position)
    {
        // Keep TwoWay bindings in place and avoid scheduling a seek for playback updates.
        updatingPosition = true;
        try
        {
            SetCurrentValue(PositionProperty, position);
        }
        finally
        {
            updatingPosition = false;
        }
    }

    private static double? ReadDuration(MpvContext context)
    {
        try
        {
            return context.Duration.Get();
        }
        catch (MpvException error) when (error.Code == (int)MpvError.PropertyUnavailable)
        {
            return null;
        }
    }

    private void OnStartFile(object? sender, MpvStartFileEventArgs e)
    {
        startedEntryId = e.PlayListEntryId;
    }

    private void OnFileLoaded(object? sender, EventArgs e)
    {
        // FileLoaded has no entry ID. Capture the ID from the preceding MPV event
        // before posting to the UI, where a newer Source may already be active.
        var entryId = startedEntryId;
        Dispatcher.UIThread.Post(() =>
        {
            if (sender is not MpvContext context || context != MpvContext || currentEntryId != entryId)
            {
                return;
            }

            HasMedia = true;
            Status = null;
            RunPlaybackAction(ApplyVideoTrack);
            RunPlaybackAction(ApplyAudioTrack);
            RunPlaybackAction(LoadExternalSubtitles);
            RunPlaybackAction(ApplySubtitleTrack);
            RunPlaybackAction(ApplySecondarySubtitleTrack);
            RefreshTracks(context);
        });
    }

    private void OnEndFile(object? sender, MpvEndFileEventArgs e)
    {
        if (e.Reason is not (MpvEndFileReason.EndOfFile or MpvEndFileReason.Error))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (sender is not MpvContext context || context != MpvContext || currentEntryId != e.PlayListEntryId)
            {
                return;
            }

            updateTimer.Stop();
            currentEntryId = null;
            ResetMediaState();
            if (e.Reason == MpvEndFileReason.Error)
            {
                Status = $"Could not play media. {context.ErrorString(e.Error)}";
            }
            else
            {
                Status = "Playback ended";
                PlaybackFinished?.Invoke(this, EventArgs.Empty);
            }
        });
    }

    private void OnTracksChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (HasMedia && sender is MpvContext context && context == MpvContext)
            {
                RefreshTracks(context);
            }
        });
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

    private void ResetMediaState()
    {
        loadedSubtitleFiles.Clear();
        HasMedia = false;
        CanSeek = false;
        Duration = null;
        requestedSeek = null;
        PublishPosition(0);
        Tracks = Array.Empty<MpvTrack>();
    }

    private void RunPlaybackAction(Action<MpvContext> action)
    {
        if (MpvContext is not { } context)
        {
            return;
        }

        try
        {
            action(context);
        }
        catch (MpvException error)
        {
            Status = error.Message;
        }
    }
}
