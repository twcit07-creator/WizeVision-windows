using Serilog.Core;
using Serilog.Events;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.Logging;

/// <summary>
/// Serilog sink + in-memory log buffer.
/// Used by Diagnostics window to show latest logs in production.
/// 
/// Important:
/// This class sanitizes sensitive values before keeping logs in memory.
/// </summary>
public sealed class InMemoryLogSink : ILogEventSink, ILogBufferService
{
    private readonly object _lock = new();
    private readonly Queue<string> _lines = new();
    private readonly int _limit;

    public InMemoryLogSink(DiagnosticsOptions options)
    {
        _limit = Math.Max(
            100,
            options.InMemoryLogLineLimit);
    }

    public void Emit(LogEvent logEvent)
    {
        var timestamp = logEvent.Timestamp
            .ToLocalTime()
            .ToString("yyyy-MM-dd HH:mm:ss.fff");

        var level = logEvent.Level.ToString();

        var message = logEvent.RenderMessage();

        if (logEvent.Exception is not null)
        {
            message += $" | Exception: {logEvent.Exception.GetType().Name}: {logEvent.Exception.Message}";
        }

        Add($"{timestamp} [{level}] {message}");
    }

    public void Add(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        var sanitized = Sanitize(line);

        lock (_lock)
        {
            _lines.Enqueue(sanitized);

            while (_lines.Count > _limit)
            {
                _lines.Dequeue();
            }
        }
    }

    public IReadOnlyList<string> GetLatestLines()
    {
        lock (_lock)
        {
            return _lines.ToList();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _lines.Clear();
        }
    }

    private static string Sanitize(string value)
    {
        var clean = value;

        clean = MaskAfterKeyword(clean, "Authorization:");
        clean = MaskAfterKeyword(clean, "Bearer ");
        clean = MaskAfterKeyword(clean, "X-Refresh-Token:");
        clean = MaskAfterKeyword(clean, "refreshToken");
        clean = MaskAfterKeyword(clean, "sessionToken");
        clean = MaskAfterKeyword(clean, "accessToken");
        clean = MaskAfterKeyword(clean, "pin");
        clean = MaskAfterKeyword(clean, "password");

        return clean;
    }

    private static string MaskAfterKeyword(
        string value,
        string keyword)
    {
        var index = value.IndexOf(
            keyword,
            StringComparison.OrdinalIgnoreCase);

        if (index < 0)
            return value;

        var start = index + keyword.Length;

        if (start >= value.Length)
            return value;

        var end = value.IndexOfAny(
            [' ', ',', ';', '\r', '\n', '"', '\''],
            start);

        if (end < 0)
            end = value.Length;

        return value[..start] + " ***" + value[end..];
    }
}