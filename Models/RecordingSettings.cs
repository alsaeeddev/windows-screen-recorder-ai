using System;

namespace ScreenRecorder.Models;

public enum VideoQuality
{
    Q720p,
    Q1080p,
    Q4K,
    Custom
}

public enum AudioSource
{
    None,
    SystemOnly,
    MicOnly,
    Both
}

public class RecordingSettings
{
    // Video
    public VideoQuality Quality { get; set; } = VideoQuality.Q1080p;
    public int CustomWidth { get; set; } = 1920;
    public int CustomHeight { get; set; } = 1080;
    public int TargetFps { get; set; } = 30;
    public int Crf { get; set; } = 18; // 0=lossless, 51=worst; 18 is visually lossless

    // Audio
    public AudioSource AudioSource { get; set; } = AudioSource.Both;
    public int MicDeviceIndex { get; set; } = 0;

    // Output
    public string OutputDirectory { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);

    // Encoding preset: ultrafast for low CPU, slower for smaller files
    public string EncoderPreset { get; set; } = "veryfast";

    public (int Width, int Height) GetResolution() => Quality switch
    {
        VideoQuality.Q720p  => (1280, 720),
        VideoQuality.Q1080p => (1920, 1080),
        VideoQuality.Q4K    => (3840, 2160),
        _                   => (CustomWidth, CustomHeight)
    };

    public string GenerateFileName() =>
        $"Recording_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.mp4";
}
