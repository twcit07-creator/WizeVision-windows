using System.IO;
using WizeVision.Attendance.Agent.Configuration;

namespace WizeVision.Attendance.Agent.Logging;

/// <summary>
/// Central place for all log file paths.
/// Logs are stored under AppData so the app can run without admin permission.
/// </summary>
public sealed class LogPaths
{
    private readonly StorageOptions _storageOptions;

    public LogPaths(StorageOptions storageOptions)
    {
        _storageOptions = storageOptions;
    }

    public string LogsDirectory
    {
        get
        {
            var directory = Path.Combine(
                _storageOptions.GetAppDataDirectory(),
                "Logs");

            Directory.CreateDirectory(directory);

            return directory;
        }
    }

    public string CurrentLogFilePath
    {
        get
        {
            return Path.Combine(
                LogsDirectory,
                "agent-.log");
        }
    }

    public string DiagnosticsExportDirectory
    {
        get
        {
            var directory = Path.Combine(
                _storageOptions.GetAppDataDirectory(),
                "Diagnostics");

            Directory.CreateDirectory(directory);

            return directory;
        }
    }
}