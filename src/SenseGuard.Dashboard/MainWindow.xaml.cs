using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using SenseGuard.Dashboard.Services;
using SenseGuard.Dashboard.ViewModels;

namespace SenseGuard.Dashboard;

public partial class MainWindow : Window
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;

    // Title bar colors, written as 0x00BBGGRR (Windows' format).
    private const int DarkCaptionColor = 0x0016110E;  // #0E1116
    private const int LightCaptionColor = 0x00F9F7F6; // #F6F7F9

    public MainWindow(ShellViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        DataContext = viewModel;

        SourceInitialized += (_, _) => ApplyTitleBar(themeService.IsDark);
        themeService.ThemeChanged += ApplyTitleBar;
    }

    /// <summary>
    /// Asks Windows to draw the title bar to match the current theme (Windows 11; ignored elsewhere).
    /// </summary>
    private void ApplyTitleBar(bool isDark)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return; // the native window doesn't exist yet; SourceInitialized will call us again
        }

        var darkMode = isDark ? 1 : 0;
        DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref darkMode, sizeof(int));

        var captionColor = isDark ? DarkCaptionColor : LightCaptionColor;
        DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}