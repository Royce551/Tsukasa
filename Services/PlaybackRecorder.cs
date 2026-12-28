using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Avalonia;
using HanumanInstitute.LibMpv;
using HanumanInstitute.LibMpv.Core;
using Tsukasa.Controls;

namespace Tsukasa.Services;

internal sealed class PlaybackRecorder : IDisposable
{
    internal sealed record PlaybackEvent(DateTime End, string Source, double Duration, int Drops,
        double Position, string Buffered, string Waiting, double? SeekTarget);

    internal sealed record LogEntry(DateTime Time, string Level, string Prefix, string Text);

    internal sealed record Sample(DateTime Time, double Position, string Audio, string Sync, double UiAge,
        double? FrameAge, string OutputDrops, string DecoderDrops, string Input, string Buffered,
        string Waiting, string Paused, double DrawRate, double PeakUi, double PeakFrame);

    // Keep our observation IDs separate from those allocated by the wrapper.
    private const ulong FirstId = 1UL << 48;
    private static readonly string[] properties =
    [
        "audio-pts", "avsync", "frame-drop-count", "decoder-frame-drop-count",
        "hwdec-current", "estimated-vf-fps", "display-fps", "video-format", "pause", "seeking",
        "cache-speed", "demuxer-cache-duration", "paused-for-cache", "cache-buffering-state",
        "demuxer-cache-idle", "video-bitrate", "audio-bitrate"
    ];

    private const int Capacity = 60;
    private readonly object gate = new();
    private readonly Dictionary<string, string> values = new();
    private readonly Queue<LogEntry> messages = new(Capacity);
    private readonly Queue<Sample> history = new(Capacity);
    private readonly PlaybackEvent?[] events = new PlaybackEvent?[Capacity];
    private readonly Timer sampler;
    private int nextEvent;
    private long lastHeartbeat;
    private long previousSample;
    private long lastFrame;
    private int frames;
    private double peakUiGap;
    private double peakFrameGap;
    private volatile bool playing;
    private volatile string buffered = "—";
    private volatile string waiting = "—";

    public MpvOpenGlView? Renderer { get; private set; }

    public PlaybackRecorder(MpvOpenGlView view)
    {
        Renderer = view;
        lastHeartbeat = Stopwatch.GetTimestamp();
        previousSample = lastHeartbeat;
        view.DetachedFromVisualTree += OnDetached;
        view.FrameRendered += OnFrame;
        view.SeekIssued += OnSeekIssued;
        view.MpvContext.LogMessage += OnLogMessage;
        view.MpvContext.RequestLogMessages("warn");
        view.MpvContext.PropertyChanged += OnProperty;
        for (var i = 0; i < properties.Length; i++)
        {
            view.MpvContext.ObserveProperty(FirstId + (ulong)i, properties[i], MpvFormat.String);
        }

        // Keep sampling while the dispatcher is busy.
        sampler = new Timer(TakeSample, null, 500, 500);
    }

    public void Heartbeat()
    {
        var now = Stopwatch.GetTimestamp();
        var previous = Interlocked.Exchange(ref lastHeartbeat, now);
        var gap = Stopwatch.GetElapsedTime(previous, now).TotalMilliseconds;
        peakUiGap = Math.Max(peakUiGap, gap);
        if (gap >= 200)
        {
            RecordEvent("UI", gap);
        }
    }

    private void OnFrame()
    {
        Interlocked.Increment(ref frames);
        if (!playing)
        {
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var previous = Interlocked.Exchange(ref lastFrame, now);
        if (previous == 0)
        {
            return;
        }

        var gap = Stopwatch.GetElapsedTime(previous, now).TotalMilliseconds;
        peakFrameGap = Math.Max(peakFrameGap, gap);
        if (gap >= 75)
        {
            RecordEvent("GL", gap);
        }
    }

    private void OnSeekIssued(double target) => RecordEvent("Seek", seekTarget: target);

    private void RecordEvent(string source, double duration = 0, int drops = 0, double? seekTarget = null)
    {
        // UI, MPV and compositor callbacks publish complete records without waiting for each other.
        var entry = new PlaybackEvent(DateTime.Now, source, duration, drops, Renderer?.ObservedPosition ?? 0, buffered, waiting, seekTarget);
        var index = Interlocked.Increment(ref nextEvent) - 1;
        Volatile.Write(ref events[index % Capacity], entry);
    }

    private string Value(string key) => values.GetValueOrDefault(key, "—");

    private void OnLogMessage(object? sender, MpvLogMessageEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Text))
        {
            return;
        }

        var entry = new LogEntry(DateTime.Now, e.Level, e.Prefix, e.Text.TrimEnd());
        lock (gate)
        {
            if (messages.Count == Capacity)
            {
                messages.Dequeue();
            }

            messages.Enqueue(entry);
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
            var value = e.Data as string ?? "—";
            var previous = Value(e.Name);
            values[e.Name] = value;
            switch (e.Name)
            {
                case "demuxer-cache-duration":
                    buffered = value;
                    break;
                case "paused-for-cache":
                    waiting = value;
                    break;
                case "pause":
                case "seeking":
                    // A short pause or seek can begin and end between samples.
                    Interlocked.Exchange(ref lastFrame, 0);
                    playing = Value("pause") == "no" && Value("seeking") != "yes";
                    break;
                case "frame-drop-count":
                case "decoder-frame-drop-count":
                    if (int.TryParse(previous, out var before) && int.TryParse(value, out var after) && after > before)
                    {
                        var source = e.Name == "frame-drop-count" ? "Output" : "Decoder";
                        RecordEvent(source, drops: after - before);
                    }
                    break;
            }
        }
    }

    private void TakeSample(object? state)
    {
        lock (gate)
        {
            var heartbeat = Volatile.Read(ref lastHeartbeat);
            var frame = Volatile.Read(ref lastFrame);
            var now = Stopwatch.GetTimestamp();
            var elapsed = Stopwatch.GetElapsedTime(previousSample, now).TotalSeconds;
            previousSample = now;
            var drawRate = Interlocked.Exchange(ref frames, 0) / elapsed;
            var uiAge = Stopwatch.GetElapsedTime(heartbeat, now).TotalMilliseconds;
            double? frameAge = null;
            if (frame != 0 && playing)
            {
                frameAge = Stopwatch.GetElapsedTime(frame, now).TotalMilliseconds;
            }

            if (history.Count == Capacity)
            {
                history.Dequeue();
            }

            history.Enqueue(new Sample(DateTime.Now, Renderer?.ObservedPosition ?? 0, Value("audio-pts"), Value("avsync"), uiAge,
                frameAge, Value("frame-drop-count"), Value("decoder-frame-drop-count"), Value("cache-speed"),
                buffered, waiting, Value("pause"), drawRate, Math.Max(uiAge, Volatile.Read(ref peakUiGap)),
                Math.Max(frameAge ?? 0, Volatile.Read(ref peakFrameGap))));
        }
    }

    public (Sample[] Samples, PlaybackEvent?[] Events, LogEntry[] Messages, Dictionary<string, string> Values) Snapshot()
    {
        lock (gate)
        {
            return (history.ToArray(), (PlaybackEvent?[])events.Clone(), messages.ToArray(), new(values));
        }
    }

    private void OnDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Dispose();
    }

    public void Dispose()
    {
        var view = Renderer;
        if (view is null)
        {
            return;
        }

        Renderer = null;
        sampler.Dispose();
        view.DetachedFromVisualTree -= OnDetached;
        view.FrameRendered -= OnFrame;
        view.SeekIssued -= OnSeekIssued;
        view.MpvContext.LogMessage -= OnLogMessage;
        view.MpvContext.RequestLogMessages("no");
        view.MpvContext.PropertyChanged -= OnProperty;
        for (var i = 0; i < properties.Length; i++)
        {
            view.MpvContext.UnobserveProperty(FirstId + (ulong)i);
        }
    }
}
