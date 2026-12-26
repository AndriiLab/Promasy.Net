using Microsoft.AspNetCore.Http;

namespace Promasy.Modules.Auth.Helpers;

internal static class RefreshTokenCookieHelper
{
    private const string RefreshTokenCookieKey = "refresh_token";
    
    public static void SetCookie(HttpResponse response, string token, DateTime refreshExpiryTime)
    {
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            // the cookie alone is enough to refresh and revoke, so other sites must not be able to send it
            SameSite = SameSiteMode.Strict,
            Expires = refreshExpiryTime
        };
        response.Cookies.Append(RefreshTokenCookieKey, token, cookieOptions);
    }

    public static void DeleteCookie(HttpResponse response)
    {
        response.Cookies.Delete(RefreshTokenCookieKey, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict });
    }

    public static string? GetFromCookie(HttpRequest request)
    {
        return request.Cookies.TryGetValue(RefreshTokenCookieKey, out var rt) ? rt : null;
    }
}