using System.Text.Json;
using System.Text.Json.Serialization;

namespace WizeVision.Attendance.Agent.Utilities;

public static class JsonDefaults
{
    /// <summary>
    /// Shared JSON settings for all API requests/responses and local payload serialization.
    /// Backend expects enum values as strings like CHECK_IN, IDLE_START, LUNCH_BREAK.
    /// </summary>
    public static readonly JsonSerializerOptions Web = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    public static string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, Web);
    }

    public static T? Deserialize<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;

        return JsonSerializer.Deserialize<T>(json, Web);
    }
}