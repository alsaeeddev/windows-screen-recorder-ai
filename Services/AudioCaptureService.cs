using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using ScreenRecorder.Models;

namespace ScreenRecorder.Services;

/// <summary>
/// Captures audio from system loopback (WASAPI) and/or microphone (WaveIn),
/// mixes them, and writes to a temporary WAV file for FFmpeg to mux in.
/// </summary>
public sealed class AudioCaptureService : IDisposable
{
    private WasapiLoopbackCapture? _loopback;
    private WaveInEvent?           _mic;
    private WaveFileWriter?        _writer;
    private BufferedWaveProvider?  _loopbackBuffer;
    private BufferedWaveProvider?  _micBuffer;
    private MixingSampleProvider?  _mixer;
    private CancellationTokenSource? _cts;
    private Task?                  _mixTask;

    public string TempAudioFile { get; } =
        Path.Combine(Path.GetTempPath(), $"sr_audio_{Guid.NewGuid():N}.wav");

    public bool IsCapturing { get; private set; }

    public void Start(AudioSource source, int micDeviceIndex = 0)
    {
        if (IsCapturing) return;
        IsCapturing = true;
        _cts = new CancellationTokenSource();

        // Define a common wave format for the output (16-bit PCM, 44100 Hz, stereo)
        var outFmt = new WaveFormat(44100, 16, 2);
        _writer = new WaveFileWriter(TempAudioFile, outFmt);

        // --- System audio via WASAPI loopback ---
        if (source == AudioSource.SystemOnly || source == AudioSource.Both)
        {
            _loopback = new WasapiLoopbackCapture();
            _loopbackBuffer = new BufferedWaveProvider(_loopback.WaveFormat)
            {
                BufferDuration = TimeSpan.FromSeconds(5),
                DiscardOnBufferOverflow = true
            };
            _loopback.DataAvailable += (_, e) =>
            {
                if (e.BytesRecorded > 0)
                    _loopbackBuffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
            };
            _loopback.StartRecording();
        }

        // --- Microphone via WaveIn ---
        if (source == AudioSource.MicOnly || source == AudioSource.Both)
        {
            _mic = new WaveInEvent
            {
                DeviceNumber = micDeviceIndex,
                WaveFormat   = new WaveFormat(44100, 1) // Mono mic
            };
            _micBuffer = new BufferedWaveProvider(_mic.WaveFormat)
            {
                BufferDuration = TimeSpan.FromSeconds(5),
                DiscardOnBufferOverflow = true
            };
            _mic.DataAvailable += (_, e) =>
            {
                if (e.BytesRecorded > 0)
                    _micBuffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
            };
            _mic.StartRecording();
        }

        // Mix loop — blend both sources and write to WAV
        _mixTask = Task.Factory.StartNew(() => MixLoop(outFmt, _cts.Token),
            _cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private void MixLoop(WaveFormat outFmt, CancellationToken ct)
    {
        // Convert each source to the unified format then mix
        ISampleProvider? loopbackSp = null;
        ISampleProvider? micSp      = null;

        if (_loopbackBuffer != null)
        {
            var cvt = new WaveFormatConversionProvider(outFmt, _loopbackBuffer);
            loopbackSp = cvt.ToSampleProvider();
        }

        if (_micBuffer != null)
        {
            // Upmix mono mic to stereo
            var monoToStereo = new MonoToStereoSampleProvider(_micBuffer.ToSampleProvider());
            var cvt = new WaveFormatConversionProvider(outFmt, monoToStereo.ToWaveProvider16());
            micSp = cvt.ToSampleProvider();
        }

        // Choose provider(s)
        ISampleProvider? provider = (loopbackSp, micSp) switch
        {
            (not null, not null) => new MixingSampleProvider(new[] { loopbackSp, micSp }),
            (not null, null)     => loopbackSp,
            (null, not null)     => micSp,
            _                   => null
        };

        if (provider == null || _writer == null) return;

        var buf = new float[outFmt.SampleRate * outFmt.Channels / 10]; // 100ms
        while (!ct.IsCancellationRequested)
        {
            int read = provider.Read(buf, 0, buf.Length);
            if (read > 0)
            {
                // Convert float samples → 16-bit PCM bytes
                byte[] pcm = new byte[read * 2];
                for (int i = 0; i < read; i++)
                {
                    short s = (short)Math.Clamp(buf[i] * 32767f, short.MinValue, short.MaxValue);
                    pcm[i * 2]     = (byte)(s & 0xFF);
                    pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
                }
                lock (_writer) _writer.Write(pcm, 0, pcm.Length);
            }
            else
            {
                Thread.Sleep(10);
            }
        }
    }

    public void Stop()
    {
        if (!IsCapturing) return;
        IsCapturing = false;
        _cts?.Cancel();
        _loopback?.StopRecording();
        _mic?.StopRecording();
        _mixTask?.Wait(3000);
        lock (_writer ?? new object()) _writer?.Flush();
        _writer?.Dispose();
        _loopback?.Dispose();
        _mic?.Dispose();
    }

    public void Dispose()
    {
        Stop();
        try { if (File.Exists(TempAudioFile)) File.Delete(TempAudioFile); } catch { }
    }
}
