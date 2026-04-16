using System;
using System.Windows;
using ScreenRecorder.ViewModels;

namespace ScreenRecorder;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = (MainViewModel)DataContext;
        _vm.SetOwner(this);
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Register global hotkeys after window handle is created
        _vm.RegisterHotkeys(this);
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _vm.Dispose();
    }
}
