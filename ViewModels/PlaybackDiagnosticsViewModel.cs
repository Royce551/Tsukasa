using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.ComponentModel;
using Tsukasa.Controls;
using Tsukasa.Services;

namespace Tsukasa.ViewModels;

internal sealed partial class PlaybackDiagnosticsViewModel : ViewModelBase, IDisposable
{
    private readonly Func<MpvOpenGlView?> activeRenderer;
    private readonly DispatcherTimer heartbeat = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private PlaybackRecorder? recorder;
    private PlaybackRecorder.PlaybackEvent?[] previousEvents = [];
    private PlaybackRecorder.LogEntry? lastMessage;
    private PlaybackRecorder.Sample? lastSample;
    private readonly List<string> historyRows = new();

    public PlaybackDiagnosticsViewModel(Func<MpvOpenGlView?> activeRenderer)
    {
        this.activeRenderer = activeRenderer;
        heartbeat.Tick += (_, _) => UpdateRenderer();
    }

    [ObservableProperty]
    public partial string Status { get; private set; } = "";

    [ObservableProperty]
    public partial string Playback { get; private set; } = "";

    [ObservableProperty]
    public partial string Rendering { get; private set; } = "";

    [ObservableProperty]
    public partial string Input { get; private set; } = "";

    [ObservableProperty]
    public partial string History { get; private set; } = "";

    [ObservableProperty]
    public partial string EventLog { get; private set; } = "";

    [ObservableProperty]
    public partial string MpvLog { get; private set; } = "No warnings or errors.";

    public void Start()
    {
        UpdateRenderer();
        heartbeat.Start();
        Refresh();
    }

    private void UpdateRenderer()
    {
        var view = activeRenderer();
        if (view is null || !view.IsAttachedToVisualTree())
        {
            recorder?.Dispose();
            return;
        }

        if (view != recorder?.Renderer)
        {
            recorder?.Dispose();
            recorder = new PlaybackRecorder(view);
        }

        recorder.Heartbeat();
    }

    public void Refresh()
    {
        Status = recorder?.Renderer is null ? "Waiting for playback" : "Recording";
        if (recorder is null)
        {
            EventLog = "No events recorded.";
            return;
        }

        var (samples, events, messages, values) = recorder.Snapshot();
        if (!events.SequenceEqual(previousEvents))
        {
            previousEvents = events;
            var entries = events.OfType<PlaybackRecorder.PlaybackEvent>().OrderByDescending(entry => entry.End);
            EventLog = string.Join(Environment.NewLine, entries.Select(FormatEvent).DefaultIfEmpty("No events recorded."));
        }

        if (lastMessage != messages.LastOrDefault())
        {
            lastMessage = messages.LastOrDefault();
            // MPV can deliver each line of one warning as a separate event.
            var lines = messages.Select(entry => $"{entry.Time:HH:mm:ss.fff}  {entry.Level}  [{entry.Prefix}] {entry.Text}");
            MpvLog = string.Join(Environment.NewLine, lines.DefaultIfEmpty("No warnings or errors."));
        }

        UpdateHistory(samples);
        if (samples.Length == 0)
        {
            Playback = "";
            Rendering = "";
            Input = "";
            return;
        }

        string Value(string key) => values.GetValueOrDefault(key, "—");
        var sample = samples[^1];
        Playback = $"""
            Position   {sample.Position:0.##} s
            Audio   {Number(sample.Audio)} s
            A/V difference   {Number(sample.Sync, 1000)} ms
            Paused   {sample.Paused}     Seeking   {Value("seeking")}
            {Value("video-format")}   ·   {Number(Value("estimated-vf-fps"))} fps   ·   {Number(Value("display-fps"))} Hz
            """;
        Rendering = $"""
            Hardware decoder   {Value("hwdec-current")}
            GL draws/s   {sample.DrawRate:0.0}
            Drops   {sample.OutputDrops} output   ·   {sample.DecoderDrops} decoder
            Longest GL gap   {sample.PeakFrame:0} ms
            Longest UI gap   {sample.PeakUi:0} ms
            """;
        Input = $"""
            Read rate   {Number(sample.Input, 1.0 / 1048576)} MiB/s
            Buffered ahead   {Number(sample.Buffered)} s
            Buffering   {sample.Waiting}   ·   {Number(Value("cache-buffering-state"))}%
            Reader idle   {Value("demuxer-cache-idle")}
            {Number(Value("video-bitrate"), 0.000001)} Mb/s video   ·   {Number(Value("audio-bitrate"), 0.001)} kb/s audio
            """;
    }

    private void UpdateHistory(PlaybackRecorder.Sample[] samples)
    {
        if (lastSample == samples.LastOrDefault())
        {
            return;
        }

        // A delayed UI tick can cover several samples. Format only the rows we haven't shown yet.
        var firstNew = Array.IndexOf(samples, lastSample) + 1;
        if (firstNew == 0)
        {
            historyRows.Clear();
        }

        for (var i = firstNew; i < samples.Length; i++)
        {
            historyRows.Insert(0, FormatSample(samples[i]));
        }

        historyRows.RemoveRange(samples.Length, historyRows.Count - samples.Length);
        lastSample = samples.LastOrDefault();
        History = string.Join(Environment.NewLine, historyRows);
    }

    private static string Number(string text, double scale = 1)
    {
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return (value * scale).ToString("0.##", CultureInfo.InvariantCulture);
        }

        return "—";
    }

    private static string FormatSample(PlaybackRecorder.Sample sample)
    {
        var age = sample.FrameAge?.ToString("0") ?? "—";
        return $"{sample.Time:HH:mm:ss.fff} {sample.Position,8:0.##} {Number(sample.Audio),8} " +
            $"{Number(sample.Sync, 1000),7} {sample.UiAge,6:0} {age,6} {sample.OutputDrops,5} {sample.DecoderDrops,5} " +
            $"{Number(sample.Input, 1.0 / 1048576),7} {Number(sample.Buffered),6} {sample.Waiting,5} {sample.Paused,5}";
    }

    private static string FormatEvent(PlaybackRecorder.PlaybackEvent entry)
    {
        string description;
        if (entry.SeekTarget is double target)
        {
            description = $"{entry.End:HH:mm:ss.fff}                 Seek to {target:0.###} s";
        }
        else if (entry.Drops == 0)
        {
            var start = entry.End - TimeSpan.FromMilliseconds(entry.Duration);
            description = $"{start:HH:mm:ss.fff} - {entry.End:HH:mm:ss.fff}  {entry.Source} {entry.Duration,5:0} ms";
        }
        else
        {
            description = $"{entry.End:HH:mm:ss.fff}                 {entry.Source} drops +{entry.Drops}";
        }

        return $"{description,-47} Pos {entry.Position,7:0.##} s  Buf {Number(entry.Buffered),5} s  Wait {entry.Waiting}";
    }

    public void Dispose()
    {
        heartbeat.Stop();
        recorder?.Dispose();
    }
}
