using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace SenseGuard.Dashboard.Services;

public enum AppTheme
{
    System,
    Light,
    Dark
}

/// <summary>
/// Switches the dashboard between light and dark palettes at runtime,
/// follows the Windows setting in "System" mode, and remembers the user's choice.
/// </summary>
public sealed class ThemeService
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SenseGuard",
        "dashboard-theme.json");

    public AppTheme SelectedTheme { get; private set; } = AppTheme.System;

    /// <summary>The theme actually showing right now (System resolves to Light or Dark).</summary>
    public bool IsDark { get; private set; } = true;

    /// <summary>Raised after the palette changes. The argument is true for dark.</summary>
    public event Action<bool>? ThemeChanged;

    public void Initialize()
    {
        SelectedTheme = LoadSavedTheme();
        ApplyCurrent();

        // In System mode, follow Windows live when the user changes their Windows theme.
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && SelectedTheme == AppTheme.System)
            {
                Application.Current?.Dispatcher.InvokeAsync(ApplyCurrent);
            }
        };
    }

    public void SetTheme(AppTheme theme)
    {
        SelectedTheme = theme;
        SaveTheme(theme);
        ApplyCurrent();
    }

    private void ApplyCurrent()
    {
        IsDark = SelectedTheme switch
        {
            AppTheme.Light => false,
            AppTheme.Dark => true,
            _ => !WindowsUsesLightTheme()
        };

        var palette = new ResourceDictionary
        {
            Source = new Uri(
                $"pack://application:,,,/Themes/Colors.{(IsDark ? "Dark" : "Light")}.xaml",
                UriKind.Absolute)
        };

        // Position 0 in App.xaml is always the active color palette.
        Application.Current.Resources.MergedDictionaries[0] = palette;
        ThemeChanged?.Invoke(IsDark);
    }

    private static bool WindowsUsesLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");

        return key?.GetValue("AppsUseLightTheme") is int value && value == 1;
    }

    private static AppTheme LoadSavedTheme()
    {
        try
        {
            if (File.Exists(SettingsPath) &&
                Enum.TryParse<AppTheme>(JsonSerializer.Deserialize<string>(File.ReadAllText(SettingsPath)), out var theme))
            {
                return theme;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A missing or unreadable preference is not an error: fall back to System.
        }

        return AppTheme.System;
    }

    private static void SaveTheme(AppTheme theme)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(theme.ToString()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Failing to save a preference should never crash the app.
        }
    }
}