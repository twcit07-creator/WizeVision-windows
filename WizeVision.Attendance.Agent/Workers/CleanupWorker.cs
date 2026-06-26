using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.IO;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Data;
using WizeVision.Attendance.Agent.Logging;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.Workers;

/// <summary>
/// Cleans old synced offline queue records and old log files.
/// 
/// Important:
/// - Unsynced offline queue records are never deleted.
/// - Current log file is never deleted.
/// - This worker is safe for production.
/// </summary>
public sealed class CleanupWorker : BackgroundService
{
    private static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(12);

    private readonly IAppRepository _repository;
    private readonly IClockService _clock;
    private readonly LogPaths _logPaths;
    private readonly DiagnosticsOptions _diagnosticsOptions;
    private readonly ILogger<CleanupWorker> _logger;

    public CleanupWorker(
        IAppRepository repository,
        IClockService clock,
        LogPaths logPaths,
        DiagnosticsOptions diagnosticsOptions,
        ILogger<CleanupWorker> logger)
    {
        _repository = repository;
        _clock = clock;
        _logPaths = logPaths;
        _diagnosticsOptions = diagnosticsOptions;
        _logger = logger;

        _diagnosticsOptions.Validate();
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Cleanup worker started. LogRetentionDays={LogRetentionDays}",
            _diagnosticsOptions.LogRetentionDays);

        try
        {
            await Task.Delay(
                FirstRunDelay,
                stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCleanupAsync(stoppingToken);

                await Task.Delay(
                    CleanupInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected cleanup worker error.");

                try
                {
                    await Task.Delay(
                        TimeSpan.FromMinutes(30),
                        stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }

        _logger.LogInformation("Cleanup worker stopped.");
    }

    private async Task RunCleanupAsync(
        CancellationToken ct)
    {
        var retentionDays = Math.Max(
            1,
            _diagnosticsOptions.LogRetentionDays);

        var olderThanUtc = _clock.UtcNow.AddDays(-retentionDays);

        _logger.LogInformation(
            "Running cleanup. OlderThanUtc={OlderThanUtc}",
            _clock.ToUtcIso(olderThanUtc));

        await _repository.DeleteSyncedOfflineItemsOlderThanAsync(
            olderThanUtc,
            ct);

        DeleteOldLogFiles(
            olderThanUtc);

        _logger.LogInformation("Cleanup completed.");
    }

    private void DeleteOldLogFiles(
        DateTimeOffset olderThanUtc)
    {
        var logsDirectory = _logPaths.LogsDirectory;

        if (!Directory.Exists(logsDirectory))
            return;

        var files = Directory.GetFiles(
            logsDirectory,
            "*.log",
            SearchOption.TopDirectoryOnly);

        var deletedCount = 0;

        foreach (var file in files)
        {
            try
            {
                var info = new FileInfo(file);

                if (!info.Exists)
                    continue;

                if (IsCurrentLogFile(info))
                    continue;

                if (info.LastWriteTimeUtc >= olderThanUtc.UtcDateTime)
                    continue;

                info.Delete();
                deletedCount++;
            }
            catch (IOException ex)
            {
                _logger.LogDebug(
                    ex,
                    "Could not delete log file because it is in use. File={File}",
                    file);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogDebug(
                    ex,
                    "Could not delete log file because access was denied. File={File}",
                    file);
            }
        }

        if (deletedCount > 0)
        {
            _logger.LogInformation(
                "Old log files deleted. Count={Count}",
                deletedCount);
        }
    }

    private static bool IsCurrentLogFile(
        FileInfo fileInfo)
    {
        /*
         * Serilog file path is configured as agent-.log,
         * actual rolling files become like:
         * agent-20260617.log
         * 
         * We avoid deleting today's file by checking UTC/local last write.
         */
        return fileInfo.LastWriteTimeUtc.Date == DateTime.UtcNow.Date;
    }
}