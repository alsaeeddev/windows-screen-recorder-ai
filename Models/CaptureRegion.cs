namespace ScreenRecorder.Models;

/// <summary>Defines a rectangular screen region to capture.</summary>
public class CaptureRegion
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public static CaptureRegion FullScreen(System.Windows.Forms.Screen? screen = null)
    {
        var s = screen ?? System.Windows.Forms.Screen.PrimaryScreen!;
        return new CaptureRegion
        {
            X = s.Bounds.X,
            Y = s.Bounds.Y,
            Width = s.Bounds.Width,
            Height = s.Bounds.Height
        };
    }

    // FFmpeg expects even dimensions
    public int SafeWidth  => Width  % 2 == 0 ? Width  : Width  - 1;
    public int SafeHeight => Height % 2 == 0 ? Height : Height - 1;

    public override string ToString() =>
        $"{Width}×{Height} at ({X},{Y})";
}
