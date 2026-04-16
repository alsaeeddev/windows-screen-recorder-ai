using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using ScreenRecorder.Controls;
using ScreenRecorder.Models;
using ScreenRecorder.Services;

namespace ScreenRecorder.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    // ── Services ─────────────────────────────────────────────────────────────
    private FFmpegService?        _ffmpeg;
    private ScreenCaptureService? _capture;
    private AudioCaptureService?  _audio;
    private HotkeyService?        _hotkeys;

    // ── State ─────────────────────────────────────────────────────────────────
    private bool   _isRecording;
    private bool   _isPaused;
    private string _statusText      = "Ready";
    private string _durationText    = "00:00:00";
    private string _outputFilePath  = string.Empty;
    private string _ffmpegPath      = string.Empty;
    private string _regionText      = "Full Screen";
    private int    _selectedQuality = 1; // index into quality list
    private int    _selectedAudio   = 3; // Both
    private bool   _ffmpegFound;

    private Timer?    _durationTimer;
    private DateTime  _recordingStart;
    private TimeSpan  _pausedDuration;
    private DateTime? _pauseStart;

    public RecordingSettings Settings { get; } = new RecordingSettings();
    public CaptureRegion Region { get; private set; } = CaptureRegion.FullScreen();

    // ── Public Properties ─────────────────────────────────────────────────────
    public bool IsRecording
    {
        get => _isRecording;
        private set { _isRecording = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanStart)); OnPropertyChanged(nameof(CanStop)); OnPropertyChanged(nameof(CanPause)); }
    }

    public bool IsPaused
    {
        get => _isPaused;
        private set { _isPaused = value; OnPropertyChanged(); OnPropertyChanged(nameof(PauseButtonText)); }
    }

    public string StatusText
    {
        get => _statusText;
        private set { _statusText = value; OnPropertyChanged(); }
    }

    public string DurationText
    {
        get => _durationText;
        private set { _durationText = value; OnPropertyChanged(); }
    }

    public string OutputFilePath
    {
        get => _outputFilePath;
        private set { _outputFilePath = value; OnPropertyChanged(); }
    }

    public string FfmpegPath
    {
        get => _ffmpegPath;
        set
        {
            _ffmpegPath = value;
            FfmpegFound = FFmpegService.ValidateFfmpeg(value);
            OnPropertyChanged();
        }
    }

    public bool FfmpegFound
    {
        get => _ffmpegFound;
        private set { _ffmpegFound = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanStart)); }
    }

    public string RegionText
    {
        get => _regionText;
        private set { _regionText = value; OnPropertyChanged(); }
    }

    public string PauseButtonText => IsPaused ? "▶  Resume" : "⏸  Pause";

    public bool CanStart  => !IsRecording && FfmpegFound;
    public bool CanStop   => IsRecording;
    public bool CanPause  => IsRecording;

    // Settings bindings
    public int SelectedQuality
    {
        get => _selectedQuality;
        set
        {
            _selectedQuality = value;
            Settings.Quality = (VideoQuality)value;
            OnPropertyChanged();
        }
    }

    public int SelectedAudio
    {
        get => _selectedAudio;
        set
        {
            _selectedAudio = value;
            Settings.AudioSource = (AudioSource)value;
            OnPropertyChanged();
        }
    }

    public string OutputDirectory
    {
        get => Settings.OutputDirectory;
        set { Settings.OutputDirectory = value; OnPropertyChanged(); }
    }

    // ── Commands ──────────────────────────────────────────────────────────────
    public ICommand StartCommand        { get; }
    public ICommand StopCommand         { get; }
    public ICommand PauseCommand        { get; }
    public ICommand SelectRegionCommand { get; }
    public ICommand SetFullScreenCommand{ get; }
    public ICommand BrowseFfmpegCommand { get; }
    public ICommand BrowseOutputCommand { get; }
    public ICommand OpenOutputCommand   { get; }

    private Window? _owner;

    public MainViewModel()
    {
        // Auto-detect ffmpeg next to the exe
        string exeDir   = AppDomain.CurrentDomain.BaseDirectory;
        string candidate = Path.Combine(exeDir, "ffmpeg", "ffmpeg.exe");
        FfmpegPath = candidate; // setter validates

        StartCommand         = new RelayCommand(_ => StartRecording(),   _ => CanStart);
        StopCommand          = new RelayCommand(_ => StopRecording(),    _ => CanStop);
        PauseCommand         = new RelayCommand(_ => TogglePause(),      _ => CanPause);
        SelectRegionCommand  = new RelayCommand(_ => SelectRegion());
        SetFullScreenCommand = new RelayCommand(_ => UseFullScreen());
        BrowseFfmpegCommand  = new RelayCommand(_ => BrowseFfmpeg());
        BrowseOutputCommand  = new RelayCommand(_ => BrowseOutput());
        OpenOutputCommand    = new RelayCommand(_ => OpenOutput(), _ => !string.IsNullOrEmpty(OutputFilePath));
    }

    public void SetOwner(Window window) => _owner = window;

    public void RegisterHotkeys(Window window)
    {
        _hotkeys = new HotkeyService(window);
        _hotkeys.StartStopPressed    += () => Application.Current.Dispatcher.Invoke(ToggleStartStop);
        _hotkeys.PauseResumePressed  += () => Application.Current.Dispatcher.Invoke(TogglePause);
    }

    // ── Recording Logic ───────────────────────────────────────────────────────
    private void StartRecording()
    {
        if (!FfmpegFound) { StatusText = "FFmpeg not found!"; return; }

        string outFile = Path.Combine(Settings.OutputDirectory, Settings.GenerateFileName());
        if (!Directory.Exists(Settings.OutputDirectory))
            Directory.CreateDirectory(Settings.OutputDirectory);

        OutputFilePath = outFile;
        StatusText     = "Recording…";
        IsRecording    = true;
        IsPaused       = false;
        _pausedDuration = TimeSpan.Zero;
        _pauseStart     = null;
        _recordingStart = DateTime.UtcNow;

        // Start duration timer
        _durationTimer = new Timer(_ => UpdateDuration(), null, 0, 500);

        // Services
        _ffmpeg  = new FFmpegService(_ffmpegPath);
        _audio   = new AudioCaptureService();
        _capture = new ScreenCaptureService(_ffmpeg);

        _ffmpeg.Start(Region, Settings);

        if (Settings.AudioSource != AudioSource.None)
            _audio.Start(Settings.AudioSource, Settings.MicDeviceIndex);

        _capture.Start(Region, Settings.TargetFps);
    }

    private void StopRecording()
    {
        if (!IsRecording) return;

        StatusText  = "Saving…";
        IsRecording = false;
        IsPaused    = false;

        _durationTimer?.Dispose();
        _durationTimer = null;

        // Stop capture FIRST (flushes remaining frames)
        _capture?.Stop();

        // Stop audio
        _audio?.Stop();

        // Stop FFmpeg, mux audio+video
        string? audioFile = (_audio != null && Settings.AudioSource != AudioSource.None)
            ? _audio.TempAudioFile : null;

        _ffmpeg?.StopAndMux(audioFile, OutputFilePath);

        // Cleanup
        _audio?.Dispose();
        _capture?.Dispose();
        _ffmpeg?.Dispose();
        _audio = null; _capture = null; _ffmpeg = null;

        StatusText   = $"Saved: {Path.GetFileName(OutputFilePath)}";
        DurationText = "00:00:00";
    }

    private void TogglePause()
    {
        if (!IsRecording) return;
        IsPaused = !IsPaused;
        if (_ffmpeg != null)
        {
            if (IsPaused) { _ffmpeg.Pause(); _pauseStart = DateTime.UtcNow; StatusText = "Paused"; }
            else          { _ffmpeg.Resume(); if (_pauseStart.HasValue) _pausedDuration += DateTime.UtcNow - _pauseStart.Value; _pauseStart = null; StatusText = "Recording…"; }
        }
    }

    private void ToggleStartStop()
    {
        if (IsRecording) StopRecording();
        else             StartRecording();
    }

    private void UpdateDuration()
    {
        if (!IsRecording) return;
        var elapsed = (DateTime.UtcNow - _recordingStart) - _pausedDuration;
        if (IsPaused && _pauseStart.HasValue)
            elapsed -= (DateTime.UtcNow - _pauseStart.Value);
        Application.Current.Dispatcher.Invoke(() =>
            DurationText = elapsed.ToString(@"hh\:mm\:ss"));
    }

    // ── Region Selection ──────────────────────────────────────────────────────
    private void SelectRegion()
    {
        var selector = new RegionSelectorWindow();
        if (selector.ShowDialog() == true && selector.SelectedRegion != null)
        {
            Region = selector.SelectedRegion;
            RegionText = Region.ToString();
        }
    }

    private void UseFullScreen()
    {
        Region = CaptureRegion.FullScreen();
        RegionText = "Full Screen";
    }

    // ── File Dialogs ──────────────────────────────────────────────────────────
    private void BrowseFfmpeg()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title  = "Locate ffmpeg.exe",
            Filter = "ffmpeg.exe|ffmpeg.exe|All files|*.*"
        };
        if (dlg.ShowDialog() == true)
            FfmpegPath = dlg.FileName;
    }

    private void BrowseOutput()
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description         = "Select output folder for recordings",
            SelectedPath        = Settings.OutputDirectory,
            ShowNewFolderButton = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            OutputDirectory = dlg.SelectedPath;
    }

    private void OpenOutput()
    {
        if (!string.IsNullOrEmpty(OutputFilePath) && File.Exists(OutputFilePath))
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{OutputFilePath}\"");
    }

    // ── INotifyPropertyChanged ───────────────────────────────────────────────
    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _hotkeys?.Dispose();
        if (IsRecording) StopRecording();
    }
}

// ── Simple RelayCommand ───────────────────────────────────────────────────────
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    { _execute = execute; _canExecute = canExecute; }

    public bool CanExecute(object? p) => _canExecute?.Invoke(p) ?? true;
    public void Execute(object? p)    => _execute(p);
    public event EventHandler? CanExecuteChanged
    {
        add    => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}
