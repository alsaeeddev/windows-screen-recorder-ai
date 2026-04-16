using System.Windows;

namespace ScreenRecorder;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Set unhandled exception handler
        DispatcherUnhandledException += (s, ex) =>
        {
            MessageBox.Show($"An unexpected error occurred:\n\n{ex.Exception.Message}",
                "Screen Recorder – Error", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };
    }
}
