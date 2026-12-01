namespace SenseGuard.Data;

/// <summary>
/// One shared location for the database file, so the Service and the
/// Dashboard always use the same database.
/// </summary>
public static class DatabasePaths
{
    public static string DefaultDatabasePath { get; } = BuildDefaultPath();

    private static string BuildDefaultPath()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SenseGuard");

        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "senseguard.db");
    }
}