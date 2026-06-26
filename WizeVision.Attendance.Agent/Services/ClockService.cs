using Microsoft.Extensions.Logging;
using WizeVision.Attendance.Agent.Configuration;

namespace WizeVision.Attendance.Agent.Services;

/// <summary>
/// Central clock implementation.
/// 
/// Important:
/// - All backend/API/database timestamps use UTC.
/// - Company timezone is only for UI and diagnostics display.
/// </summary>
public sealed class ClockService : IClockService
{
    private readonly TimeZoneInfo _companyTimeZone;
    private readonly ILogger<ClockService> _logger;

    public ClockService(
        AppOptions appOptions,
        ILogger<ClockService> logger)
    {
        _logger = logger;
        _companyTimeZone = ResolveTimeZone(appOptions.CompanyTimeZone);

        _logger.LogInformation(
            "Clock service initialized. CompanyTimeZone={TimeZoneId}",
            _companyTimeZone.Id);
    }

    public DateTimeOffset UtcNow =>
        DateTimeOffset.UtcNow;

    public DateTimeOffset ToCompanyTime(DateTimeOffset utcTime)
    {
        var normalizedUtc = utcTime.ToUniversalTime();

        var companyDateTime = TimeZoneInfo.ConvertTime(
            normalizedUtc,
            _companyTimeZone);

        return companyDateTime;
    }

    public string FormatCompanyDateTime(DateTimeOffset utcTime)
    {
        var companyTime = ToCompanyTime(utcTime);

        return companyTime.ToString("dd-MMM-yyyy hh:mm:ss tt");
    }

    public string FormatCompanyTime(DateTimeOffset utcTime)
    {
        var companyTime = ToCompanyTime(utcTime);

        return companyTime.ToString("hh:mm:ss tt");
    }

    public string ToUtcIso(DateTimeOffset value)
    {
        return value
            .ToUniversalTime()
            .ToString("O");
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return TimeZoneInfo.Utc;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            var windowsId = TryMapIanaToWindows(timeZoneId);

            if (!string.IsNullOrWhiteSpace(windowsId))
            {
                return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
            }

            throw new InvalidOperationException(
                $"Timezone '{timeZoneId}' was not found on this Windows system.");
        }
        catch (InvalidTimeZoneException ex)
        {
            throw new InvalidOperationException(
                $"Timezone '{timeZoneId}' is invalid on this Windows system.",
                ex);
        }
    }

    private static string? TryMapIanaToWindows(string timeZoneId)
    {
        if (string.Equals(
                timeZoneId,
                "Asia/Kolkata",
                StringComparison.OrdinalIgnoreCase))
        {
            return "India Standard Time";
        }

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(
                timeZoneId,
                out var windowsId))
        {
            return windowsId;
        }

        return null;
    }
}