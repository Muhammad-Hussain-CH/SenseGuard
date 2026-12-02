using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SenseGuard.Dashboard.ViewModels;

namespace SenseGuard.Dashboard;

public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;

    public MainWindow(ShellViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => ApplyDarkTitleBar();
    }

    /// <summary>
    /// Asks Windows to draw the title bar dark, matching the app (Windows 11; ignored elsewhere).
    /// </summary>
    private void ApplyDarkTitleBar()
    {
        var handle = new WindowInteropHelper(this).Handle;

        var darkMode = 1;
        DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref darkMode, sizeof(int));

        // Colors here are written as 0x00BBGGRR: this is #0E1116, the window background.
        var captionColor = 0x0016110E;
        DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}