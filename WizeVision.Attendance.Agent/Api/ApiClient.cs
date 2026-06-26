using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Contracts;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Machine;
using WizeVision.Attendance.Agent.Security;
using WizeVision.Attendance.Agent.Utilities;

namespace WizeVision.Attendance.Agent.Api;

public sealed class ApiClient : IApiClient
{
    private const string HeaderAppKey = "X-App-Key";
    private const string HeaderMachineId = "X-Machine-Id";
    private const string HeaderMachineName = "X-Machine-Name";
    private const string HeaderRefreshToken = "X-Refresh-Token";

    private readonly HttpClient _httpClient;
    private readonly ApiOptions _apiOptions;
    private readonly ISecureTokenStore _tokenStore;
    private readonly IMachineIdentityService _machineIdentity;
    private readonly ILogger<ApiClient> _logger;

    public ApiClient(
        HttpClient httpClient,
        ApiOptions apiOptions,
        ISecureTokenStore tokenStore,
        IMachineIdentityService machineIdentity,
        ILogger<ApiClient> logger)
    {
        _httpClient = httpClient;
        _apiOptions = apiOptions;
        _tokenStore = tokenStore;
        _machineIdentity = machineIdentity;
        _logger = logger;

        _apiOptions.Validate();

        _httpClient.BaseAddress = BuildBaseUri(_apiOptions.BaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(_apiOptions.TimeoutSeconds);
    }

    public async Task<bool> IsApiOnlineAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var request = CreateRequest(
                HttpMethod.Get,
                "attendance/idle-reasons",
                requiresAuth: false);

            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            var online = response.IsSuccessStatusCode;

            _logger.LogInformation(
                "API online check result: {Online}. Status={Status}",
                online,
                (int)response.StatusCode);

            return online;
        }
        catch (Exception ex) when (
            ex is HttpRequestException ||
            ex is TaskCanceledException ||
            ex is TimeoutException)
        {
            _logger.LogWarning(
                ex,
                "API online check failed.");

            return false;
        }
    }

    public async Task<PinLoginResponse> PinLoginAsync(
        string email,
        string pin,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email cannot be empty.", nameof(email));

        if (string.IsNullOrWhiteSpace(pin))
            throw new ArgumentException("PIN cannot be empty.", nameof(pin));

        _logger.LogInformation(
            "PIN login requested for {Email}.",
            email);

        var body = new PinLoginRequest
        {
            Email = email.Trim(),
            Pin = pin,
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            AppVersion = _machineIdentity.AppVersion
        };

        var loginResponse = await PostForDataAsync<PinLoginRequest, PinLoginResponse>(
            "attendance/auth/pin-login",
            body,
            requiresAuth: false,
            ct);

        _tokenStore.SaveAccessToken(loginResponse.SessionToken);

        if (!string.IsNullOrWhiteSpace(loginResponse.RefreshToken))
        {
            _tokenStore.SaveRefreshToken(loginResponse.RefreshToken);
            _logger.LogInformation("Refresh token saved.");
        }
        else
        {
            _logger.LogWarning(
                "PIN login response did not contain refresh token. App will require login again after access token expiry.");
        }

        _logger.LogInformation(
            "PIN login succeeded for {Email}. EmployeeId={EmployeeId}",
            loginResponse.Email,
            loginResponse.EmployeeId);

        return loginResponse;
    }

    public async Task<bool> RefreshAccessTokenAsync(
        CancellationToken ct = default)
    {
        var refreshToken = _tokenStore.GetRefreshToken();

        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            _logger.LogWarning("Cannot refresh access token because refresh token is missing.");
            return false;
        }

        _logger.LogInformation("Refreshing access token.");

        try
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "auth/refresh",
                requiresAuth: false);

            request.Headers.TryAddWithoutValidation(
                HeaderRefreshToken,
                refreshToken);

            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead,
                ct);

            var responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Token refresh failed. Status={Status}, Body={Body}",
                    (int)response.StatusCode,
                    responseBody);

                return false;
            }

            var apiResponse = DeserializeApiResponse<AuthRefreshResponse>(
                responseBody,
                "auth/refresh");

            if (apiResponse.Data is null ||
                string.IsNullOrWhiteSpace(apiResponse.Data.AccessToken))
            {
                _logger.LogWarning(
                    "Token refresh response did not contain access token.");

                return false;
            }

            _tokenStore.SaveAccessToken(apiResponse.Data.AccessToken);

            if (!string.IsNullOrWhiteSpace(apiResponse.Data.RefreshToken))
            {
                _tokenStore.SaveRefreshToken(apiResponse.Data.RefreshToken);
            }

            _logger.LogInformation("Access token refreshed successfully.");
            return true;
        }
        catch (Exception ex) when (
            ex is HttpRequestException ||
            ex is TaskCanceledException ||
            ex is JsonException ||
            ex is ApiRequestException)
        {
            _logger.LogWarning(
                ex,
                "Token refresh request failed.");

            return false;
        }
    }

    public async Task SendAttendanceEventAsync(
        AttendanceEventType eventType,
        DateTimeOffset eventTimeUtc,
        string? notes = null,
        CancellationToken ct = default)
    {
        var body = new AttendanceEventRequest
        {
            EventType = eventType,
            EventTime = eventTimeUtc.ToUniversalTime(),
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            Notes = notes
        };

        await PostForDataAsync<AttendanceEventRequest, object>(
            "attendance/event",
            body,
            requiresAuth: true,
            ct);
    }

    public async Task SendHeartbeatAsync(
        DateTimeOffset heartbeatTimeUtc,
        CancellationToken ct = default)
    {
        var body = new HeartbeatRequest
        {
            HeartbeatTime = heartbeatTimeUtc.ToUniversalTime(),
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            MachineName = _machineIdentity.MachineName,
            AppVersion = _machineIdentity.AppVersion
        };

        await PostForDataAsync<HeartbeatRequest, object>(
            "attendance/heartbeat",
            body,
            requiresAuth: true,
            ct);
    }

    public async Task SendIdleStartAsync(
        DateTimeOffset idleStartActualUtc,
        CancellationToken ct = default)
    {
        var body = new IdleStartRequest
        {
            IdleStartActual = idleStartActualUtc.ToUniversalTime(),
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await PostForDataAsync<IdleStartRequest, object>(
            "attendance/idle-start",
            body,
            requiresAuth: true,
            ct);
    }

    public async Task SendIdleEndAsync(
        DateTimeOffset returnTimeUtc,
        IdleReason reason,
        CancellationToken ct = default)
    {
        var body = new IdleEndRequest
        {
            ReturnTime = returnTimeUtc.ToUniversalTime(),
            Reason = reason,
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await PostForDataAsync<IdleEndRequest, object>(
            "attendance/idle-end",
            body,
            requiresAuth: true,
            ct);
        await PostForDataAsync<IdleEndRequest, object>(
            "attendance/event",
            body,
            requiresAuth: true,
            ct
            );
    }

    public async Task SendAutoCheckoutAsync(
        DateTimeOffset checkoutTimeUtc,
        CancellationToken ct = default)
    {
        var body = new AutoCheckoutRequest
        {
            CheckoutTime = checkoutTimeUtc.ToUniversalTime(),
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        await PostForDataAsync<AutoCheckoutRequest, object>(
            "attendance/auto-checkout",
            body,
            requiresAuth: true,
            ct);
    }

    public async Task<ResumeResponse> SendResumeAsync(
        DateTimeOffset resumeTimeUtc,
        IdleReason reason,
        CancellationToken ct = default)
    {
        var body = new ResumeRequest
        {
            ResumeTime = resumeTimeUtc.ToUniversalTime(),
            Reason = reason,
            MachineIdentifier = _machineIdentity.MachineIdentifier
        };

        return await PostForDataAsync<ResumeRequest, ResumeResponse>(
            "attendance/resume",
            body,
            requiresAuth: true,
            ct);
    }

    public async Task<OfflineSyncResponse> SyncOfflineEventsAsync(
        IReadOnlyList<OfflineSyncEvent> events,
        CancellationToken ct = default)
    {
        if (events.Count == 0)
        {
            return new OfflineSyncResponse
            {
                TotalReceived = 0,
                SuccessCount = 0,
                FailedCount = 0,
                Results = []
            };
        }

        var body = new OfflineSyncRequest
        {
            MachineIdentifier = _machineIdentity.MachineIdentifier,
            Events = events
        };

        return await PostForDataAsync<OfflineSyncRequest, OfflineSyncResponse>(
            "attendance/sync",
            body,
            requiresAuth: true,
            ct);
    }

    private async Task<TResponse> PostForDataAsync<TRequest, TResponse>(
        string path,
        TRequest body,
        bool requiresAuth,
        CancellationToken ct)
    {
        var responseBody = await SendWithRefreshRetryAsync(
            path,
            body,
            requiresAuth,
            ct);

        if (typeof(TResponse) == typeof(object) ||
            string.IsNullOrWhiteSpace(responseBody))
        {
            return default!;
        }

        var apiResponse = DeserializeApiResponse<TResponse>(
            responseBody,
            path);

        if (apiResponse.Data is null)
        {
            if (apiResponse.Success)
                return default!;

            throw new ApiRequestException(
                $"Request to {path} failed.",
                HttpStatusCode.BadRequest,
                responseBody);
        }

        return apiResponse.Data;
    }

    private async Task<string> SendWithRefreshRetryAsync<TRequest>(
        string path,
        TRequest body,
        bool requiresAuth,
        CancellationToken ct)
    {
        using var firstRequest = CreateJsonPostRequest(
            path,
            body,
            requiresAuth);

        using var firstResponse = await _httpClient.SendAsync(
            firstRequest,
            HttpCompletionOption.ResponseContentRead,
            ct);

        if (firstResponse.StatusCode != HttpStatusCode.Unauthorized ||
            !requiresAuth)
        {
            return await HandleResponseAsync(
                firstResponse,
                path,
                ct);
        }

        var firstBody = await firstResponse.Content.ReadAsStringAsync(ct);

        _logger.LogWarning(
            "HTTP 401 on {Path}. Trying access-token refresh. Body={Body}",
            path,
            firstBody);

        var refreshed = await RefreshAccessTokenAsync(ct);

        if (!refreshed)
        {
            _tokenStore.ClearAllTokens();

            throw new SessionExpiredException(
                "Session expired. Please login again.");
        }

        using var retryRequest = CreateJsonPostRequest(
            path,
            body,
            requiresAuth: true);

        using var retryResponse = await _httpClient.SendAsync(
            retryRequest,
            HttpCompletionOption.ResponseContentRead,
            ct);

        return await HandleResponseAsync(
            retryResponse,
            path,
            ct);
    }

    private async Task<string> HandleResponseAsync(
        HttpResponseMessage response,
        string path,
        CancellationToken ct)
    {
        var responseBody = await response.Content.ReadAsStringAsync(ct);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _tokenStore.ClearAllTokens();

            _logger.LogWarning(
                "HTTP 401 on {Path}. Body={Body}",
                path,
                responseBody);

            throw new SessionExpiredException(
                "Session expired. Please login again.");
        }

        if (response.StatusCode == HttpStatusCode.BadRequest ||
            response.StatusCode == HttpStatusCode.Forbidden ||
            (int)response.StatusCode == 422)
        {
            _logger.LogWarning(
                "Business/API error on {Path}. Status={Status}. Body={Body}",
                path,
                (int)response.StatusCode,
                responseBody);

            throw new ApiRequestException(
                $"Request to {path} failed.",
                response.StatusCode,
                responseBody);
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "HTTP request failed on {Path}. Status={Status}. Body={Body}",
                path,
                (int)response.StatusCode,
                responseBody);

            throw new HttpRequestException(
                $"Request to {path} failed with HTTP {(int)response.StatusCode}.");
        }

        return responseBody;
    }

    private HttpRequestMessage CreateJsonPostRequest<TRequest>(
        string path,
        TRequest body,
        bool requiresAuth)
    {
        var request = CreateRequest(
            HttpMethod.Post,
            path,
            requiresAuth);

        var json = JsonSerializer.Serialize(
            body,
            JsonDefaults.Web);

        request.Content = new StringContent(
            json,
            Encoding.UTF8,
            "application/json");

        return request;
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        bool requiresAuth)
    {
        var request = new HttpRequestMessage(
            method,
            NormalizeRelativePath(path));

        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));

        request.Headers.TryAddWithoutValidation(
            HeaderAppKey,
            _apiOptions.WindowsAppKey);

        request.Headers.TryAddWithoutValidation(
            HeaderMachineId,
            _machineIdentity.MachineIdentifier);

        request.Headers.TryAddWithoutValidation(
            HeaderMachineName,
            _machineIdentity.MachineName);

        if (requiresAuth)
        {
            var accessToken = _tokenStore.GetAccessToken();

            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        accessToken);
            }
        }

        return request;
    }

    private static ApiResponse<T> DeserializeApiResponse<T>(
        string responseBody,
        string path)
    {
        try
        {
            var result = JsonSerializer.Deserialize<ApiResponse<T>>(
                responseBody,
                JsonDefaults.Web);

            if (result is null)
            {
                throw new ApiRequestException(
                    $"Empty API response from {path}.",
                    HttpStatusCode.BadRequest,
                    responseBody);
            }

            if (result.Failed)
            {
                throw new ApiRequestException(
                    result.Message ?? $"API returned failed response for {path}.",
                    HttpStatusCode.BadRequest,
                    responseBody);
            }

            return result;
        }
        catch (JsonException ex)
        {
            throw new ApiRequestException(
                $"Invalid JSON response from {path}.",
                HttpStatusCode.BadRequest,
                responseBody,
                ex);
        }
    }

    private static Uri BuildBaseUri(string baseUrl)
    {
        var normalized = baseUrl.Trim();

        if (!normalized.EndsWith("/", StringComparison.Ordinal))
            normalized += "/";

        return new Uri(normalized, UriKind.Absolute);
    }

    private static string NormalizeRelativePath(string path)
    {
        return path.TrimStart('/');
    }
}