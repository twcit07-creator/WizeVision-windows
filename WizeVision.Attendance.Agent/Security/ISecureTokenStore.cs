namespace WizeVision.Attendance.Agent.Security;

/// <summary>
/// Stores sensitive authentication tokens securely on the local Windows machine.
/// Implementation must never store raw tokens in plain text.
/// </summary>
public interface ISecureTokenStore
{
    /// <summary>
    /// Saves the short-lived JWT access token.
    /// </summary>
    void SaveAccessToken(string accessToken);

    /// <summary>
    /// Gets the short-lived JWT access token.
    /// Returns null when token does not exist.
    /// </summary>
    string? GetAccessToken();

    /// <summary>
    /// Saves the long-lived refresh token.
    /// </summary>
    void SaveRefreshToken(string refreshToken);

    /// <summary>
    /// Gets the long-lived refresh token.
    /// Returns null when token does not exist.
    /// </summary>
    string? GetRefreshToken();

    /// <summary>
    /// Deletes only the access token.
    /// Useful when access token expires but refresh token still exists.
    /// </summary>
    void ClearAccessToken();

    /// <summary>
    /// Deletes both access token and refresh token.
    /// Use this when user logs out, refresh fails, or session becomes invalid.
    /// </summary>
    void ClearAllTokens();

    /// <summary>
    /// Returns true when an access token exists locally.
    /// This does not mean the token is valid on backend.
    /// </summary>
    bool HasAccessToken { get; }

    /// <summary>
    /// Returns true when a refresh token exists locally.
    /// This does not mean the refresh token is valid on backend.
    /// </summary>
    bool HasRefreshToken { get; }
}