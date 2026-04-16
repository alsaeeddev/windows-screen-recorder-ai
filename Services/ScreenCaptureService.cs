using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ScreenRecorder.Models;

namespace ScreenRecorder.Services;

/// <summary>
/// Captures screen frames using GDI BitBlt — the fastest method available on Windows.
/// Runs on a dedicated background thread and pushes raw BGR24 frames to FFmpegService.
/// </summary>
public sealed class ScreenCaptureService : IDisposable
{
    // ── Win32 P/Invokes ───────────────────────────────────────────────────────
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy,
        IntPtr hdcSrc, int x1, int y1, TernaryRasterOperations rop);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr ho);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(out CURSORINFO pci);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop,
        IntPtr hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

    [Flags] enum TernaryRasterOperations : uint { SRCCOPY = 0x00CC0020 }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    struct CURSORINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }
    // ─────────────────────────────────────────────────────────────────────────

    private readonly FFmpegService _ffmpeg;
    private CancellationTokenSource? _cts;
    private Task? _captureTask;

    public bool IsCapturing { get; private set; }

    public ScreenCaptureService(FFmpegService ffmpeg) => _ffmpeg = ffmpeg;

    /// <summary>Starts continuous screen capture on a background thread.</summary>
    public void Start(CaptureRegion region, int fps)
    {
        if (IsCapturing) return;
        IsCapturing = true;
        _cts = new CancellationTokenSource();
        _captureTask = Task.Factory.StartNew(
            () => CaptureLoop(region, fps, _cts.Token),
            _cts.Token,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }

    public void Stop()
    {
        if (!IsCapturing) return;
        IsCapturing = false;
        _cts?.Cancel();
        _captureTask?.Wait(3000);
    }

    private void CaptureLoop(CaptureRegion region, int fps, CancellationToken ct)
    {
        int w = region.SafeWidth;
        int h = region.SafeHeight;
        long intervalTicks = Stopwatch.Frequency / fps;

        // Allocate GDI resources once and reuse
        IntPtr screenDC     = GetDC(IntPtr.Zero);
        IntPtr memDC        = CreateCompatibleDC(screenDC);
        IntPtr hBitmap      = CreateCompatibleBitmap(screenDC, w, h);
        IntPtr hOld         = SelectObject(memDC, hBitmap);

        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb);

        var sw = Stopwatch.StartNew();
        long nextFrame = sw.ElapsedTicks;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                // Spin-wait for next frame time (more accurate than Thread.Sleep)
                while (sw.ElapsedTicks < nextFrame)
                    Thread.SpinWait(50);
                nextFrame += intervalTicks;

                // Skip frame if ffmpeg pipe is busy
                if (_ffmpeg.IsPaused || !_ffmpeg.IsRunning) continue;

                // BitBlt from screen to memory DC
                BitBlt(memDC, 0, 0, w, h, screenDC, region.X, region.Y,
                    TernaryRasterOperations.SRCCOPY);

                // Draw cursor overlay
                DrawCursor(memDC, region);

                // Lock bitmap bits and copy to managed Bitmap for GetHbitmap
                using var frame = Bitmap.FromHbitmap(hBitmap);
                var bmpData = frame.LockBits(
                    new Rectangle(0, 0, frame.Width, frame.Height),
                    ImageLockMode.ReadOnly,
                    PixelFormat.Format24bppRgb);

                try
                {
                    int stride = bmpData.Stride;
                    int dataSize = Math.Abs(stride * h);
                    byte[] rawData = new byte[dataSize];
                    Marshal.Copy(bmpData.Scan0, rawData, 0, rawData.Length);
                    _ffmpeg.WriteVideoFrame(rawData);
                }
                finally
                {
                    frame.UnlockBits(bmpData);
                }
            }
        }
        finally
        {
            SelectObject(memDC, hOld);
            DeleteObject(hBitmap);
            DeleteDC(memDC);
            ReleaseDC(IntPtr.Zero, screenDC);
        }
    }

    private static void DrawCursor(IntPtr dc, CaptureRegion region)
    {
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (!GetCursorInfo(out ci)) return;
        if (ci.flags != 1) return; // CURSOR_SHOWING

        int cx = ci.ptScreenPos.x - region.X;
        int cy = ci.ptScreenPos.y - region.Y;
        DrawIconEx(dc, cx, cy, ci.hCursor, 0, 0, 0, IntPtr.Zero, 0x0003);
    }

    public void Dispose() => Stop();
}
