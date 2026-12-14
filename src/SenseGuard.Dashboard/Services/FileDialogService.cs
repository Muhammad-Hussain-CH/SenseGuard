using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace SenseGuard.Dashboard.Services;

/// <summary>
/// Wraps the Windows file dialogs, so ViewModels can ask for a path without creating UI themselves.
/// </summary>
public sealed class FileDialogService
{
    /// <summary>Asks where to save a file. Returns null if the user cancels.</summary>
    public string? AskSavePath(string defaultFileName, string filter)
    {
        var dialog = new SaveFileDialog
        {
            FileName = defaultFileName,
            Filter = filter,
            AddExtension = true
        };

        return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
    }

    /// <summary>Opens a file with its default program (e.g. the PDF reader).</summary>
    public void Open(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
