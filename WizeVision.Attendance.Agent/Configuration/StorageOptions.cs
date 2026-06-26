using System.IO;

namespace WizeVision.Attendance.Agent.Configuration;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// Folder name inside user's AppData directory.
    /// Example:
    /// C:\Users\UserName\AppData\Roaming\WizeVisionAttendanceAgent
    /// </summary>
    public string AppDataFolderName { get; init; } = "WizeVisionAttendanceAgent";

    /// <summary>
    /// SQLite database file name.
    /// </summary>
    public string DatabaseFileName { get; init; } = "attendance.db";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(AppDataFolderName))
            throw new InvalidOperationException("Storage:AppDataFolderName is missing in appsettings.json.");

        if (string.IsNullOrWhiteSpace(DatabaseFileName))
            throw new InvalidOperationException("Storage:DatabaseFileName is missing in appsettings.json.");

        if (!DatabaseFileName.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Storage:DatabaseFileName must end with .db.");
    }

    public string GetAppDataDirectory()
    {
        var roamingAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData);

        var directory = Path.Combine(
            roamingAppData,
            AppDataFolderName);

        Directory.CreateDirectory(directory);

        return directory;
    }

    public string GetDatabasePath()
    {
        var directory = GetAppDataDirectory();

        return Path.Combine(
            directory,
            DatabaseFileName);
    }

    public string GetSqliteConnectionString()
    {
        return $"Data Source={GetDatabasePath()}";
    }
}