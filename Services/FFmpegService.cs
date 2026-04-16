using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using ScreenRecorder.Models;

namespace ScreenRecorder.Services;

/// <summary>
/// Manages the FFmpeg child process.
/// Video frames are piped in as raw BGR24 bytes via stdin.
/// Audio is merged from a WAV temp file in the final mux step.
/// </summary>
public sealed class FFmpegService : IDisposable
{
    private Process?    _process;
    private BinaryWriter? _stdin;
    private readonly string _ffmpegPath;

    public bool IsRunning { get; private set; }
    public bool IsPaused  { get; private set; }

    /// <summary>Path to the raw video-only temp file (no audio yet).</summary>
    public string TempVideoFile { get; } =
        Path.Combine(Path.GetTempPath(), $"sr_video_{Guid.NewGuid():N}.mp4");

    public string FfmpegPath => _ffmpegPath;

    public FFmpegService(string ffmpegPath) => _ffmpegPath = ffmpegPath;

    /// <summary>
    /// Launches FFmpeg, configured to read raw BGR24 frames from stdin and
    /// encode them to a temporary MP4 (video only; audio added later).
    /// </summary>
    public void Start(CaptureRegion region, RecordingSettings settings)
    {
        if (IsRunning) return;

        int w   = region.SafeWidth;
        int h   = region.SafeHeight;
        int fps = settings.TargetFps;

        string args =
            $"-y "                               +  // overwrite output
            $"-f rawvideo "                      +  // input format
            $"-pixel_format bgr24 "              +  // pixel format matching BitBlt output
            $"-video_size {w}x{h} "              +  // frame dimensions
            $"-framerate {fps} "                 +  // input frame rate
            $"-i pipe:0 "                        +  // read from stdin
            $"-c:v libx264 "                     +  // H.264 encoder
            $"-preset {settings.EncoderPreset} " +  // speed / quality tradeoff
            $"-crf {settings.Crf} "              +  // quality (lower = better)
            $"-pix_fmt yuv420p "                 +  // compatible pixel format
            $"-movflags +faststart "             +  // web-optimized output
            $"\"{TempVideoFile}\"";

        _process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName               = _ffmpegPath,
                Arguments              = args,
                UseShellExecute        = false,
                CreateNoWindow         = true,
                RedirectStandardInput  = true,
                RedirectStandardError  = true
            }
        };

        _process.ErrorDataReceived += (_, e) =>
        {
            // Uncomment for debugging:
            // Debug.WriteLine("[FFmpeg] " + e.Data);
        };

        _process.Start();
        _process.BeginErrorReadLine();
        _stdin = new BinaryWriter(_process.StandardInput.BaseStream);
        IsRunning = true;
    }

    /// <summary>Writes a raw BGR24 frame buffer to FFmpeg's stdin.</summary>
    public void WriteVideoFrame(byte[] frameData)
    {
        if (!IsRunning || IsPaused || _stdin == null) return;
        try
        {
            _stdin.Write(frameData);
        }
        catch (IOException)
        {
            // Pipe was closed (stop was called)
            IsRunning = false;
        }
    }

    public void Pause()  => IsPaused = true;
    public void Resume() => IsPaused = false;

    /// <summary>
    /// Closes the FFmpeg stdin pipe, waits for FFmpeg to finish encoding,
    /// then muxes video with the audio WAV file into the final MP4.
    /// </summary>
    public void StopAndMux(string? audioWavFile, string outputMp4Path)
    {
        if (!IsRunning) return;
        IsRunning = false;
        IsPaused  = false;

        // Signal EOF to FFmpeg
        try { _stdin?.Close(); } catch { }

        // Wait for FFmpeg to finish encoding the video
        _process?.WaitForExit(15000);

        // Mux video + audio into final file
        if (audioWavFile != null && File.Exists(audioWavFile) && File.Exists(TempVideoFile))
        {
            string muxArgs =
                $"-y "                         +
                $"-i \"{TempVideoFile}\" "     +  // video track
                $"-i \"{audioWavFile}\" "      +  // audio track
                $"-c:v copy "                  +  // no re-encode video
                $"-c:a aac "                   +  // encode audio as AAC
                $"-b:a 192k "                  +
                $"-shortest "                  +  // trim to shortest stream
                $"\"{outputMp4Path}\"";

            RunFfmpegSync(muxArgs);
        }
        else if (File.Exists(TempVideoFile))
        {
            // No audio — just move the video file
            File.Copy(TempVideoFile, outputMp4Path, overwrite: true);
        }

        // Cleanup temp video
        TryDelete(TempVideoFile);
    }

    /// <summary>Stops FFmpeg without muxing (used on cancel).</summary>
    public void Cancel()
    {
        IsRunning = false;
        try { _stdin?.Close(); } catch { }
        try { _process?.Kill(); } catch { }
        TryDelete(TempVideoFile);
    }

    private void RunFfmpegSync(string args)
    {
        using var p = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName        = _ffmpegPath,
                Arguments       = args,
                UseShellExecute = false,
                CreateNoWindow  = true
            }
        };
        p.Start();
        p.WaitForExit(30000);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public static bool ValidateFfmpeg(string path) =>
        File.Exists(path) && Path.GetFileName(path).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        try { _stdin?.Dispose(); } catch { }
        try { _process?.Dispose(); } catch { }
    }
}
