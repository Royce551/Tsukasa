using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;
using Tsukasa.Controls;

namespace Tsukasa.ViewModels;

internal sealed partial class PlaybackDiagnosticsViewModel : ViewModelBase, IDisposable
{
    // Keep our observation IDs separate from those allocated by the wrapper.
    private const ulong FirstId = 1UL << 48;
    private static readonly string[] properties =
    [
        "time-pos", "audio-pts", "avsync", "frame-drop-count", "decoder-frame-drop-count",
        "hwdec-current", "estimated-vf-fps", "display-fps", "video-format", "pause", "seeking",
        "cache-speed", "demuxer-cache-duration", "paused-for-cache", "cache-buffering-state",
        "demuxer-cache-idle", "video-bitrate", "audio-bitrate"
    ];

    private readonly object gate = new();
    private readonly Dictionary<string, string> values = new();
    private readonly Queue<string> history = new();
    private readonly Queue<string> events = new();
    private string recentEvents = string.Empty;
    private readonly Timer sampler;
    private MpvOpenGlView? renderer;
    private long lastHeartbeat;
    private long lastFrame;
    private double peakUiGap;
    private double peakFrameGap;
    private int frames;
    private long previousSample;
    private string recentSamples = string.Empty;
    private string latest = "Waiting for video playback.";

    public PlaybackDiagnosticsViewModel()
    {
        lastHeartbeat = Stopwatch.GetTimestamp();
        previousSample = lastHeartbeat;
        // Keep recording while the dispatcher is blocked by a resize or layout.
        sampler = new Timer(Sample, null, 500, 500);
    }

    [ObservableProperty]
    public partial string Statistics { get; private set; } = "";

    [ObservableProperty]
    public partial string History { get; private set; } = "";

    [ObservableProperty]
    public partial string EventLog { get; private set; } = "";

    public void Update(MpvOpenGlView? activeRenderer)
    {
        if (activeRenderer != renderer)
        {
            Detach();
            if (activeRenderer is not null)
            {
                Attach(activeRenderer);
            }
        }

        string statistics;
        string rows;
        string eventRows;
        lock (gate)
        {
            var now = Stopwatch.GetTimestamp();
            if (renderer is not null)
            {
                peakUiGap = Math.Max(peakUiGap, MeasureGap("UI", lastHeartbeat, now, 200));
            }

            lastHeartbeat = now;
            statistics = latest;
            rows = recentSamples;
            eventRows = recentEvents;
        }

        Statistics = statistics;
        History = rows;
        EventLog = eventRows;
    }

    private void Attach(MpvOpenGlView view)
    {
        lock (gate)
        {
            renderer = view;
            values.Clear();
            lastFrame = 0;
            frames = 0;
            peakFrameGap = 0;
            peakUiGap = 0;
            previousSample = Stopwatch.GetTimestamp();
            lastHeartbeat = previousSample;
            events.Clear();
            recentEvents = string.Empty;
            history.Clear();
            recentSamples = string.Empty;
            latest = "Collecting playback statistics...";
        }

        view.DetachedFromVisualTree += OnDetached;
        view.FrameRendered += OnFrame;
        view.MpvContext.PropertyChanged += OnProperty;
        for (var i = 0; i < properties.Length; i++)
        {
            view.MpvContext.ObserveProperty(FirstId + (ulong)i, properties[i], MpvFormat.String);
        }
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        // The player disposes its native context immediately after removing the view.
        Detach();
    }

    private void Detach()
    {
        var view = renderer;
        if (view is null)
        {
            return;
        }

        view.DetachedFromVisualTree -= OnDetached;
        view.FrameRendered -= OnFrame;
        view.MpvContext.PropertyChanged -= OnProperty;
        for (var i = 0; i < properties.Length; i++)
        {
            view.MpvContext.UnobserveProperty(FirstId + (ulong)i);
        }

        lock (gate)
        {
            renderer = null;
            latest = "Waiting for video playback.";
        }
    }

    private void OnProperty(object? sender, MpvPropertyEventArgs e)
    {
        if (e.RequestId < FirstId || e.RequestId >= FirstId + (ulong)properties.Length)
        {
            return;
        }

        lock (gate)
        {
            if (e.Data is string value)
            {
                if (e.Name is "frame-drop-count" or "decoder-frame-drop-count")
                {
                    if (int.TryParse(Value(e.Name), out var previous) &&
                        int.TryParse(value, out var current) && current > previous)
                    {
                        var source = e.Name == "frame-drop-count" ? "Output" : "Decoder";
                        RecordEvent($"{DateTime.Now:HH:mm:ss.fff}                 {source} drops +{current - previous}");
                    }
                }

                values[e.Name] = value;
            }
            else
            {
                values.Remove(e.Name);
            }

            // Even a pause or seek shorter than the sampling interval breaks frame continuity.
            if (e.Name is "pause" or "seeking")
            {
                lastFrame = 0;
            }
        }
    }

    private void OnFrame()
    {
        lock (gate)
        {
            var now = Stopwatch.GetTimestamp();
            frames++;
            if (Value("pause") != "no" || Value("seeking") == "yes")
            {
                return;
            }

            if (lastFrame != 0)
            {
                peakFrameGap = Math.Max(peakFrameGap, MeasureGap("GL", lastFrame, now, 75));
            }

            lastFrame = now;
        }
    }

    // Measure completed intervals directly so short stalls between samples are visible.
    private double MeasureGap(string source, long previous, long now, int thresholdMs)
    {
        var elapsed = Stopwatch.GetElapsedTime(previous, now);
        if (elapsed.TotalMilliseconds >= thresholdMs)
        {
            var end = DateTime.Now;
            var start = end - elapsed;
            RecordEvent($"{start:HH:mm:ss.fff} - {end:HH:mm:ss.fff}  {source} {elapsed.TotalMilliseconds,5:0} ms");
        }

        return elapsed.TotalMilliseconds;
    }

    private void RecordEvent(string description)
    {
        events.Enqueue($"{description,-47} Pos {Number("time-pos"),7} s  Buf {Number("demuxer-cache-duration"),5} s  Wait {Value("paused-for-cache")}");
        if (events.Count > 60)
        {
            events.Dequeue();
        }

        recentEvents = string.Join(Environment.NewLine, events.Reverse());
    }

    private string Value(string key) => values.GetValueOrDefault(key, "—");

    private string Number(string key, double scale = 1)
    {
        if (double.TryParse(Value(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return (value * scale).ToString("0.##", CultureInfo.InvariantCulture);
        }

        return "—";
    }

    private void Sample(object? state)
    {
        lock (gate)
        {
            if (renderer is null)
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var elapsed = Stopwatch.GetElapsedTime(previousSample, now).TotalSeconds;
            var renders = frames / elapsed;
            previousSample = now;
            frames = 0;
            var uiAge = Stopwatch.GetElapsedTime(lastHeartbeat, now).TotalMilliseconds;
            peakUiGap = Math.Max(peakUiGap, uiAge);
            var frameAge = "—";
            if (lastFrame != 0)
            {
                var age = Stopwatch.GetElapsedTime(lastFrame, now).TotalMilliseconds;
                peakFrameGap = Math.Max(peakFrameGap, age);
                frameAge = age.ToString("0");
            }

            var position = Number("time-pos");
            var audio = Number("audio-pts");
            var sync = Number("avsync", 1000);
            var readRate = Number("cache-speed", 1.0 / 1048576);
            var ahead = Number("demuxer-cache-duration");
            var buffering = Value("paused-for-cache");
            var drops = Value("frame-drop-count");
            var decoderDrops = Value("decoder-frame-drop-count");
            var paused = Value("pause");

            latest = $"""
                Position  {position} s     Audio  {audio} s     A/V difference  {sync} ms
                Paused  {paused}     Seeking  {Value("seeking")}     Buffering  {buffering}
                Codec  {Value("video-format")}     Hardware decoder  {Value("hwdec-current")}
                Video  {Number("estimated-vf-fps")} fps     Display  {Number("display-fps")} Hz     GL draws/s  {renders:0.0}
                Dropped frames     Output  {drops}     Decoder  {decoderDrops}
                Longest gap     UI tick  {peakUiGap:0} ms     GL draws  {peakFrameGap:0} ms

                Input  {readRate} MiB/s     Buffered ahead  {ahead} s     Reader idle  {Value("demuxer-cache-idle")}
                Buffering progress  {Number("cache-buffering-state")}%     Video  {Number("video-bitrate", 0.000001)} Mb/s     Audio  {Number("audio-bitrate", 0.001)} kb/s
                """;

            var row = $"{DateTime.Now:HH:mm:ss.fff} {position,8} {audio,8} {sync,7} {uiAge,6:0} {frameAge,6} " +
                $"{drops,5} {decoderDrops,5} {readRate,7} {ahead,6} {buffering,5} {paused,5}";
            history.Enqueue(row);
            if (history.Count > 60)
            {
                history.Dequeue();
            }

            recentSamples = string.Join(Environment.NewLine, history.Reverse());
        }
    }

    public void Dispose()
    {
        sampler.Dispose();
        Detach();
    }
}
