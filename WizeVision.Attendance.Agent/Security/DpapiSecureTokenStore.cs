using System.IO;
using System.Security.Cryptography;
using System.Text;
using WizeVision.Attendance.Agent.Configuration;

namespace WizeVision.Attendance.Agent.Security;

/// <summary>
/// Secure token storage using Windows DPAPI.
/// Tokens are encrypted per Windows user account and stored inside AppData.
/// Raw JWT/refresh tokens are never stored as plain text.
/// </summary>
public sealed class DpapiSecureTokenStore : ISecureTokenStore
{
    private const string AccessTokenFileName = "access_token.dat";
    private const string RefreshTokenFileName = "refresh_token.dat";

    private readonly StorageOptions _storageOptions;

    public DpapiSecureTokenStore(StorageOptions storageOptions)
    {
        _storageOptions = storageOptions;
    }

    public bool HasAccessToken =>
        !string.IsNullOrWhiteSpace(GetAccessToken());

    public bool HasRefreshToken =>
        !string.IsNullOrWhiteSpace(GetRefreshToken());

    public void SaveAccessToken(string accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new ArgumentException("Access token cannot be empty.", nameof(accessToken));

        SaveProtectedText(
            GetAccessTokenPath(),
            accessToken);
    }

    public string? GetAccessToken()
    {
        return LoadProtectedText(GetAccessTokenPath());
    }

    public void SaveRefreshToken(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new ArgumentException("Refresh token cannot be empty.", nameof(refreshToken));

        SaveProtectedText(
            GetRefreshTokenPath(),
            refreshToken);
    }

    public string? GetRefreshToken()
    {
        return LoadProtectedText(GetRefreshTokenPath());
    }

    public void ClearAccessToken()
    {
        DeleteFileIfExists(GetAccessTokenPath());
    }

    public void ClearAllTokens()
    {
        DeleteFileIfExists(GetAccessTokenPath());
        DeleteFileIfExists(GetRefreshTokenPath());
    }

    private string GetAccessTokenPath()
    {
        return Path.Combine(
            _storageOptions.GetAppDataDirectory(),
            AccessTokenFileName);
    }

    private string GetRefreshTokenPath()
    {
        return Path.Combine(
            _storageOptions.GetAppDataDirectory(),
            RefreshTokenFileName);
    }

    private static void SaveProtectedText(
        string filePath,
        string value)
    {
        var plainBytes = Encoding.UTF8.GetBytes(value);

        var protectedBytes = ProtectedData.Protect(
            plainBytes,
            optionalEntropy: null,
            scope: DataProtectionScope.CurrentUser);

        File.WriteAllBytes(
            filePath,
            protectedBytes);
    }

    private static string? LoadProtectedText(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        try
        {
            var protectedBytes = File.ReadAllBytes(filePath);

            var plainBytes = ProtectedData.Unprotect(
                protectedBytes,
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser);

            return Encoding.UTF8.GetString(plainBytes);
        }
        catch (CryptographicException)
        {
            DeleteFileIfExists(filePath);
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void DeleteFileIfExists(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        try
        {
            File.Delete(filePath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}