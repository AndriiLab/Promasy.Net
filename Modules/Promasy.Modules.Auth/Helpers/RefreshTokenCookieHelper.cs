using Microsoft.AspNetCore.Http;

namespace Promasy.Modules.Auth.Helpers;

/// <summary>
/// Keeps the refresh token in a cookie which scripts and other sites cannot use.
/// </summary>
internal static class RefreshTokenCookieHelper
{
    private const string RefreshTokenCookieKey = "refresh_token";
    
    public static void SetCookie(HttpResponse response, string token, DateTime refreshExpiryTime)
    {
        var cookieOptions = CreateOptions();
        cookieOptions.Expires = refreshExpiryTime;
        response.Cookies.Append(RefreshTokenCookieKey, token, cookieOptions);
    }

    public static void DeleteCookie(HttpResponse response)
    {
        response.Cookies.Delete(RefreshTokenCookieKey, CreateOptions());
    }

    public static string? GetFromCookie(HttpRequest request)
    {
        return request.Cookies.TryGetValue(RefreshTokenCookieKey, out var rt) ? rt : null;
    }

    private static CookieOptions CreateOptions() => new()
    {
        HttpOnly = true,
        // not tied to Request.IsHttps: it is false when HTTPS ends at a proxy which is not trusted
        Secure = true,
        // the cookie alone is enough to refresh and revoke, so other sites must not be able to send it
        SameSite = SameSiteMode.Strict
    };
}