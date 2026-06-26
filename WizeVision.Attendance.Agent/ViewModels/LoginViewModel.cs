using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using WizeVision.Attendance.Agent.Api;
using WizeVision.Attendance.Agent.Core;
using WizeVision.Attendance.Agent.Services;

namespace WizeVision.Attendance.Agent.ViewModels;

/// <summary>
/// ViewModel for the login window.
/// 
/// Important:
/// - PIN is not stored as a property.
/// - PasswordBox value will be passed directly from code-behind to LoginAsync.
/// - Successful login creates local session, saves tokens through ApiClient, and sends CHECK_IN through AppStateService.
/// </summary>
public sealed partial class LoginViewModel : ViewModelBase
{
    private readonly IApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly IAppStateService _appStateService;
    private readonly ILogger<LoginViewModel> _logger;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _title = "WizeVision";

    [ObservableProperty]
    private string _subtitle = "Login with your company email and PIN.";

    public LoginViewModel(
        IApiClient apiClient,
        ISessionService sessionService,
        IAppStateService appStateService,
        ILogger<LoginViewModel> logger)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _appStateService = appStateService;
        _logger = logger;
    }

    public async Task<bool> LoginAsync(
        string pin,
        CancellationToken ct = default)
    {
        if (IsBusy)
            return false;

        ClearMessages();

        var normalizedEmail = Email.Trim();

        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            SetError("Please enter your email.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(pin))
        {
            SetError("Please enter your PIN.");
            return false;
        }

        if (pin.Length < 4)
        {
            SetError("PIN must be at least 4 digits.");
            return false;
        }

        IsBusy = true;
        SetStatus("Checking server...");

        try
        {
            var online = await _apiClient.IsApiOnlineAsync(ct);

            if (!online)
            {
                SetError("Server is not reachable. Please check network connection.");
                return false;
            }

            SetStatus("Logging in...");

            var loginResponse = await _apiClient.PinLoginAsync(
    normalizedEmail,
    pin,
    ct);

            /*
             * AppStateService decides whether this is:
             * - fresh login
             * - crash/reboot recovery
             * - resume-after-auto-checkout
             *
             * Do not create session directly here.
             */
            await _appStateService.OnLoginSucceededAsync(
                loginResponse,
                isOfflineSession: false,
                ct);

            SetStatus("Login successful.");

            _logger.LogInformation(
                "Login flow completed for {Email}.",
                normalizedEmail);

            return true;
        }
        catch (ApiRequestException ex) when (ex.IsBusinessError)
        {
            _logger.LogWarning(
                ex,
                "Login rejected by backend. Status={Status}, Body={Body}",
                (int)ex.StatusCode,
                ex.ResponseBody);

            SetError("Login failed. Please check your email and PIN.");
            return false;
        }
        catch (SessionExpiredException ex)
        {
            _logger.LogWarning(
                ex,
                "Session expired during login flow.");

            SetError("Session expired. Please login again.");
            return false;
        }
        catch (Exception ex) when (IsNetworkLikeFailure(ex))
        {
            _logger.LogWarning(
                ex,
                "Login failed because backend/network is unavailable.");

            SetError("Server is not reachable. Please check network connection.");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unexpected login error.");

            SetError("Unexpected login error. Please contact IT.");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool IsNetworkLikeFailure(Exception ex)
    {
        return ex is HttpRequestException ||
               ex is TaskCanceledException ||
               ex is TimeoutException ||
               ex.InnerException is HttpRequestException ||
               ex.InnerException is TaskCanceledException ||
               ex.InnerException is TimeoutException;
    }

    public void PrepareForLogin(
    string? message = null)
    {
        ClearMessages();

        if (!string.IsNullOrWhiteSpace(message))
        {
            SetStatus(message);
        }
    }
}