using Microsoft.Win32;
using ReHatsuonTool.Localization;
using ReHatsuonTool.Models;
using ReHatsuonTool.Services;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ReHatsuonTool.ViewModels;

public class SaveViewModel : BaseViewModel
{
    private readonly AppConfig _config;
    private readonly AddLinesViewModel _addLinesVm;
    private string _exportSavedPath = string.Empty;
    private string _ymmpPath = string.Empty;
    private string _ymmpTimeline = string.Empty;
    private string _ymmpExistingCount = string.Empty;
    private string _ymmpStartTime = string.Empty;
    private string _appendStatus = string.Empty;
    private string _pythonStatus = string.Empty;
    private bool _hasExportPath;
    private bool _keepLinesAfterAppend;
    private bool _isPythonInitializing;
    private bool _isAppending;
    private string? _statusYmmpPath;
    private DispatcherTimer? _initTimer;
    private readonly CancellationToken _shutdownToken;
    private int _validLineCount;

    public SaveViewModel(AppConfig config, AddLinesViewModel addLinesVm, CancellationToken shutdownToken)
    {
        _config = config;
        _addLinesVm = addLinesVm;
        _shutdownToken = shutdownToken;
        ExportCsvCommand = new RelayCommand(ExportCsv);
        AppendToYmmpCommand = new RelayCommand(AppendToYmmp);
    }

    public ICommand ExportCsvCommand { get; }
    public ICommand AppendToYmmpCommand { get; }

    public string ExportSavedPath
    {
        get => _exportSavedPath;
        set { SetProperty(ref _exportSavedPath, value); HasExportPath = !string.IsNullOrEmpty(value); }
    }

    public bool HasExportPath { get => _hasExportPath; set => SetProperty(ref _hasExportPath, value); }
    public bool KeepLinesAfterAppend
    {
        get => _keepLinesAfterAppend;
        set => SetProperty(ref _keepLinesAfterAppend, value);
    }

    /// <summary>Persisted setting: keep a .bak copy of the project before appending.</summary>
    public bool BackupBeforeAppend
    {
        get => _config.BackupBeforeAppend;
        set
        {
            if (_config.BackupBeforeAppend == value) return;
            _config.BackupBeforeAppend = value;
            _config.Save();
            OnPropertyChanged();
        }
    }

    /// <summary>Persisted setting: keep the AquesTalk accent marks (音声记号) in the hatsuon.</summary>
    public bool IncludeAccentMarks
    {
        get => _config.IncludeAccentMarks;
        set
        {
            if (_config.IncludeAccentMarks == value) return;
            _config.IncludeAccentMarks = value;
            _config.Save();
            OnPropertyChanged();
        }
    }
    public string YmmpPath { get => _ymmpPath; set => SetProperty(ref _ymmpPath, value); }
    public string YmmpTimeline { get => _ymmpTimeline; set => SetProperty(ref _ymmpTimeline, value); }
    public string YmmpExistingCount { get => _ymmpExistingCount; set => SetProperty(ref _ymmpExistingCount, value); }
    public string YmmpStartTime { get => _ymmpStartTime; set => SetProperty(ref _ymmpStartTime, value); }

    public string AppendStatus
    {
        get => _appendStatus;
        set => SetProperty(ref _appendStatus, value);
    }

    /// <summary>State of the Python bridge, refreshed every time the page is shown.</summary>
    public string PythonStatus
    {
        get => _pythonStatus;
        set => SetProperty(ref _pythonStatus, value);
    }

    public bool CanSave => _validLineCount > 0;
    public int ValidLineCount
    {
        get => _validLineCount;
        set
        {
            SetProperty(ref _validLineCount, value);
            OnPropertyChanged(nameof(CanSave));
            OnPropertyChanged(nameof(CanAppend));
        }
    }

    /// <summary>True while the conversion engine is being initialized in the background.</summary>
    public bool IsPythonInitializing
    {
        get => _isPythonInitializing;
        private set
        {
            if (SetProperty(ref _isPythonInitializing, value))
            {
                OnPropertyChanged(nameof(CanAppend));
                OnPropertyChanged(nameof(AppendButtonText));
            }
        }
    }

    /// <summary>True while an append is running, so a double click cannot write the batch twice.</summary>
    public bool IsAppending
    {
        get => _isAppending;
        private set
        {
            if (SetProperty(ref _isAppending, value))
                OnPropertyChanged(nameof(CanAppend));
        }
    }

    public bool CanAppend => CanSave && !IsPythonInitializing && !IsAppending;

    public string AppendButtonText =>
        IsPythonInitializing ? Texts.SaveAppendButtonInitializing : Texts.SaveAppendButton;

    public void Load()
    {
        // Never block the page transition on Python startup: queue the warm-up so the page can
        // render first; CanAppend stays false and the button explains the wait meanwhile.
        StartPythonDiagnose();

        ValidLineCount = _addLinesVm.ValidLines.Count();

        var path = _config.YmmpFilePath;

        // A status message from another project would be misleading here.
        if (!string.Equals(_statusYmmpPath, path, StringComparison.OrdinalIgnoreCase))
            AppendStatus = string.Empty;

        if (!string.IsNullOrEmpty(path))
        {
            YmmpPath = path;
            YmmpTimeline = _addLinesVm.SelectedTimelineName ?? "?";
            var (Count, StartTime) = GetTimelineInfo(path, YmmpTimeline);
            YmmpExistingCount = Count;
            YmmpStartTime = StartTime;
        }
        else
        {
            YmmpPath = Texts.SaveYmmpNotSet;
            YmmpTimeline = "?";
            YmmpExistingCount = "?";
            YmmpStartTime = "?";
        }
    }

    /// <summary>
    /// Warms the conversion engine up after the page has been rendered. The work stays on the UI
    /// thread (pythonnet expects initialization and shutdown on the same thread) but runs once the
    /// fade-in is over, so entering the page is never blocked by the ~0.5 s Python start-up.
    /// </summary>
    private void StartPythonDiagnose()
    {
        if (IsPythonInitializing) return;

        // No runtime, or a successful diagnostic already cached: nothing heavy to do.
        if (!PythonHatsuonService.IsAvailable || PythonHatsuonService.IsReady)
        {
            PythonStatus = PythonHatsuonService.Diagnose();
            return;
        }

        IsPythonInitializing = true;
        PythonStatus = Texts.PythonInitializing;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            ApplyDiagnose();
            return;
        }

        // 250 ms covers the 150 ms page fade, so the hint is visible while the engine starts.
        _initTimer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _initTimer.Tick += (sender, _) =>
        {
            ((DispatcherTimer)sender!).Stop();
            _initTimer = null;
            ApplyDiagnose();
        };
        _initTimer.Start();
    }

    /// <summary>Called when the page is left: cancel a warm-up that has not started yet.</summary>
    public void Leave()
    {
        if (_initTimer is not { IsEnabled: true }) return;

        _initTimer.Stop();
        _initTimer = null;
        IsPythonInitializing = false;
    }

    private void ApplyDiagnose()
    {
        try
        {
            if (_shutdownToken.IsCancellationRequested) return;

            PythonStatus = PythonHatsuonService.Diagnose();
        }
        catch (Exception ex)
        {
            PythonStatus = string.Format(Texts.PythonNetError, ex.Message);
        }
        finally
        {
            IsPythonInitializing = false;
        }
    }

    private void ExportCsv()
    {
        var dialog = new SaveFileDialog
        {
            Title = Texts.SaveCsvDialogTitle,
            Filter = Texts.SaveCsvDialogFilter,
            DefaultExt = Texts.SaveCsvDefaultExt,
            FileName = Texts.SaveCsvDefaultFileName
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            var rows = _addLinesVm.ValidLines.Select(
                line => (Character: line.Character?.Name ?? "?", Text: line.Text));
            var csv = CsvFile.Write(rows);
            File.WriteAllText(dialog.FileName, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            ExportSavedPath = dialog.FileName;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(string.Format(Texts.SaveCsvExportFailed, ex.Message), Texts.SaveMessageBoxErrorTitle);
        }
    }

    private void AppendToYmmp()
    {
        if (IsPythonInitializing || IsAppending) return;

        IsAppending = true;
        try
        {
            AppendToYmmpCore();
        }
        finally
        {
            IsAppending = false;
        }
    }

    private void AppendToYmmpCore()
    {
        var path = _config.YmmpFilePath;
        var timeline = _addLinesVm.SelectedTimelineName ?? "";

        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            AppendStatus = Texts.SaveYmmpNotFound;
            return;
        }

        if (!PythonHatsuonService.IsAvailable)
        {
            AppendStatus = Texts.SavePythonUnavailable;
            return;
        }

        var validList = _addLinesVm.ValidLines.ToList();
        var serifItems = validList
            .Select((l, i) => (Index: i, Serif: l.Text)).ToList();
        var conversion = PythonHatsuonService.Convert(serifItems, _config.IncludeAccentMarks);

        if (!conversion.Success)
        {
            // Do not write a project whose voice items carry untranslated serifs: fail loudly
            // and keep the lines so the user can retry after fixing the environment.
            AppendStatus = string.Format(Texts.SaveConversionFailed, conversion.Error);
            return;
        }

        var lines = validList.Select((l, i) => (
            CharacterName: l.Character?.Name ?? "?",
            Serif: l.Text,
            Hatsuon: conversion.Hatsuon.GetValueOrDefault(i, string.Empty)
        ));

        var result = YmmpAppender.Append(path, timeline,
            _config.CharacterSettingsPath, lines, _config.BackupBeforeAppend);
        if (result.Success)
        {
            var now = DateTime.Now.ToString("HH:mm:ss");
            AppendStatus = string.Format(
                _config.BackupBeforeAppend ? Texts.SaveAppendSuccessBackedUp : Texts.SaveAppendSuccess,
                now, result.AppendedCount, timeline);
            _statusYmmpPath = path;

            if (!_keepLinesAfterAppend)
            {
                _addLinesVm.Lines.Clear();
                _addLinesVm.AddNewLine();
            }

            ValidLineCount = _addLinesVm.ValidLines.Count();
            var (Count, StartTime) = GetTimelineInfo(path, timeline);
            YmmpExistingCount = Count;
            YmmpStartTime = StartTime;
        }
        else
        {
            AppendStatus = string.Format(Texts.SaveYmmpAppendFailed, result.Error);
        }
    }

    private static (string Count, string StartTime) GetTimelineInfo(string ymmpPath, string timelineName)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(ymmpPath));
            var timelines = doc.RootElement.GetProperty("Timelines");
            int fps = 60;
            foreach (var tl in timelines.EnumerateArray())
            {
                var name = tl.GetProperty("Name").GetString() ?? "";
                if (name != timelineName) continue;

                if (tl.TryGetProperty("VideoInfo", out var vi) && vi.TryGetProperty("FPS", out var f))
                    fps = f.GetInt32();

                int count = 0;
                int lastEnd = 0;
                if (tl.TryGetProperty("Items", out var items))
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        if (item.TryGetProperty("$type", out var t) &&
                            t.GetString()?.Contains("VoiceItem") == true)
                            count++;

                        var frame = item.TryGetProperty("Frame", out var fr) ? fr.GetInt32() : 0;
                        var len = item.TryGetProperty("Length", out var ln) ? ln.GetInt32() : 0;
                        if (frame + len > lastEnd) lastEnd = frame + len;
                    }
                }

                var startTime = FrameToTimeString(lastEnd, fps);
                return (count.ToString(), startTime);
            }
            return ("0", string.Format(Texts.SaveYmmpStartTimeFormat, 0, 0, 0, 0, 0));
        }
        catch { return ("?", "?"); }
    }

    private static string FrameToTimeString(int totalFrames, int fps)
    {
        if (fps <= 0) fps = 60;
        int totalSeconds = totalFrames / fps;
        // int frames = totalFrames % fps;
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;
        int centiSeconds = (int)((totalFrames % fps) / (double)fps * 100);
        return string.Format(Texts.SaveYmmpStartTimeFormat, hours, minutes, seconds, centiSeconds, totalFrames);
    }
}
