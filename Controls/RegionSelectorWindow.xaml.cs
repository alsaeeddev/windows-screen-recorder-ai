using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ScreenRecorder.Models;

namespace ScreenRecorder.Controls;

/// <summary>
/// Full-screen transparent overlay that lets the user drag to select a capture region.
/// </summary>
public partial class RegionSelectorWindow : Window
{
    public CaptureRegion? SelectedRegion { get; private set; }

    private System.Windows.Point _startPoint;
    private bool _isDragging;

    public RegionSelectorWindow()
    {
        InitializeComponent();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(this);
        _isDragging = true;
        SelectionRect.Visibility = Visibility.Visible;
        CaptureMouse();
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        var current = e.GetPosition(this);

        double x = System.Math.Min(_startPoint.X, current.X);
        double y = System.Math.Min(_startPoint.Y, current.Y);
        double w = System.Math.Abs(current.X - _startPoint.X);
        double h = System.Math.Abs(current.Y - _startPoint.Y);

        SelectionRect.Margin = new Thickness(x, y, 0, 0);
        SelectionRect.Width  = w;
        SelectionRect.Height = h;

        DimensionLabel.Text    = $"{(int)w} × {(int)h}";
        DimensionLabel.Margin  = new Thickness(x, y - 24, 0, 0);
        DimensionLabel.Visibility = Visibility.Visible;
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ReleaseMouseCapture();

        var end = e.GetPosition(this);
        var dpi = VisualTreeHelper.GetDpi(this);

        double scaleX = dpi.DpiScaleX;
        double scaleY = dpi.DpiScaleY;

        int x = (int)(System.Math.Min(_startPoint.X, end.X) * scaleX);
        int y = (int)(System.Math.Min(_startPoint.Y, end.Y) * scaleY);
        int w = (int)(System.Math.Abs(end.X - _startPoint.X) * scaleX);
        int h = (int)(System.Math.Abs(end.Y - _startPoint.Y) * scaleY);

        if (w > 10 && h > 10)
        {
            SelectedRegion = new CaptureRegion { X = x, Y = y, Width = w, Height = h };
            DialogResult = true;
        }
        else
        {
            DialogResult = false;
        }
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }
}
