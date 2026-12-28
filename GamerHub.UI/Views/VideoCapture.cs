using GamerHub.UI.Services;
using System.IO;
using System.Windows;
using Forms = System.Windows.Forms;

namespace GamerHub.UI;

public partial class MainWindow
{
    private readonly Forms.ToolStripMenuItem _stopVideo = new() { Visible = false };
    private CancellationTokenSource? _videoStop;
    private Task _videoTask = Task.CompletedTask;
    private nint _videoWindow;
    private uint _videoPid;
    private bool _closingVideo;

    private void CheckVideoWindow()
    {
        if (_videoStop == null) return;
        GetWindowThreadProcessId(_videoWindow, out var current);
        if (current != _videoPid) StopVideo();
    }

    private void StopVideo()
    {
        EndRecording.IsEnabled = _stopVideo.Enabled = false;
        _videoStop?.Cancel();
    }

    private void ToggleVideo()
    {
        if (_exit || _editingShortcut || _closingVideo) return;
        if (_videoStop != null) { StopVideo(); return; }
        var window = GetForegroundWindow();
        if (_captureGame is not { } game || window != _foreground || ForegroundGame(window) != game ||
            !_model.Settings.VideoCapture) return;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == 0) return;
        _videoWindow = window;
        _videoPid = pid;
        _videoStop = new CancellationTokenSource();
        _stopVideo.Text = T("Остановить запись видео", "Stop recording");
        EndRecording.Visibility = Visibility.Visible;
        EndRecording.IsEnabled = _stopVideo.Visible = _stopVideo.Enabled = true;
        _videoTask = SaveVideoAsync(game, window, (int)pid, _videoStop);
    }

    private async Task SaveVideoAsync(Guid game, nint window, int pid, CancellationTokenSource stop)
    {
        var settings = _model.Settings;
        var sound = settings.GameAudio && GameVideo.SupportsAudio;
        var key = settings.VideoShortcut;
        string? path = null;
        void Started() => Dispatcher.InvokeAsync(() =>
        {
            if (_videoStop != stop || stop.IsCancellationRequested) return;
            _recordingSince = Environment.TickCount64;
            RefreshOverlay();
            _pending = null;
            _tray.Text = T($"● Идёт запись · {key}", $"● Recording · {key}");
            _tray.ShowBalloonTip(2000, "GameJournal", T($"Идёт запись игры. Остановить — {key}.",
                $"Recording the game. Stop with {key}."), Forms.ToolTipIcon.Info);
        });
        try
        {
            path = GameVideo.NewPath(_store.ImageFolder(game), DateTime.Now);
            await Task.Run(() => GameVideo.RecordAsync(window, pid, path, sound, Started, stop.Token));
            _store.AddPhoto(game, path);
            if (!_closingVideo)
            {
                _model.Reload();
                _pending = null;
                _tray.ShowBalloonTip(3000, T("Видео сохранено", "Video saved"), path, Forms.ToolTipIcon.Info);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            var reason = ex.GetBaseException().Message;
            if (path != null && File.Exists(path)) reason += Environment.NewLine + path;
            _tray.ShowBalloonTip(5000, T("Ошибка записи видео", "Recording error"), reason, Forms.ToolTipIcon.Error);
        }
        finally
        {
            _recordingSince = null;
            _videoStop = null;
            stop.Dispose();
            EndRecording.Visibility = Visibility.Collapsed;
            _stopVideo.Visible = false;
            _tray.Text = "GameJournal";
            RefreshCapture();
        }
    }

    private async void FinishVideoAndExit()
    {
        if (_closingVideo) return;
        _closingVideo = true;
        StopVideo();
        await _videoTask;
        ExitApp();
    }
}
