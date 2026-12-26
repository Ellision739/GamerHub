using ScreenRecorderLib;
using System.IO;

namespace GamerHub.UI.Services;

public static class GameVideo
{
    public static bool SupportsAudio => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);

    public static string NewPath(string directory, DateTime localTime)
    {
        var name = $"Video {localTime:yyyy-MM-dd HH-mm-ss}";
        var path = Path.Combine(directory, name + ".mp4");
        for (var i = 2; File.Exists(path) || Directory.Exists(path); i++)
            path = Path.Combine(directory, $"{name} ({i}).mp4");
        return path;
    }

    // The encoder and its completion callbacks must run independently of the WPF dispatcher.
    public static async Task RecordAsync(nint window, int processId, string path, bool sound,
        Action started, CancellationToken stop)
    {
        if (window == 0 || processId <= 0) throw new ArgumentException(nameof(window));
        stop.ThrowIfCancellationRequested();
        if (File.Exists(path)) throw new IOException(T("Видеофайл уже существует.", "The video file already exists."));
        var audio = new AudioOptions { IsAudioEnabled = sound && SupportsAudio };
        if (sound && SupportsAudio) audio.AudioSources.Add(new ProcessAudioSource(processId));
        using var recorder = Recorder.CreateRecorder(new RecorderOptions
        {
            SourceOptions = new SourceOptions { RecordingSources = [new WindowRecordingSource(window)] },
            AudioOptions = audio,
            VideoEncoderOptions = new VideoEncoderOptions
            {
                Framerate = 30, IsFixedFramerate = true, IsHardwareEncodingEnabled = true, IsMp4FastStartEnabled = false
            }
        });
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        recorder.OnStatusChanged += (_, e) =>
        {
            if (e.Status == RecorderStatus.Recording) ready.TrySetResult();
        };
        recorder.OnRecordingFailed += (_, e) => complete.TrySetException(new IOException(e.Error));
        recorder.OnRecordingComplete += (_, _) => complete.TrySetResult();
        recorder.Record(path);
        try
        {
            await Task.WhenAny(ready.Task, complete.Task).WaitAsync(TimeSpan.FromSeconds(15));
            if (!complete.Task.IsCompleted)
            {
                if (!stop.IsCancellationRequested) started();
                await Task.WhenAny(complete.Task, Task.Delay(Timeout.Infinite, stop));
            }
        }
        finally
        {
            if (!complete.Task.IsCompleted) recorder.Stop();
        }
        await complete.Task.WaitAsync(TimeSpan.FromSeconds(20));
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new IOException(T("Не удалось записать кадры игры.", "No game frames were recorded."));
    }
}
