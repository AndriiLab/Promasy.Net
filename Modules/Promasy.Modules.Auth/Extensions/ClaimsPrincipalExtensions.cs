using System.Security.Claims;

namespace Promasy.Modules.Auth.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Returns the value of the claim, or the default value when the claim or the user is missing.
    /// </summary>
    public static string GetClaimOrDefault(this ClaimsPrincipal? principal, string claimName, string defaultValue = "")
    {
        return principal?.Claims.FirstOrDefault(c => c.Type == claimName)?.Value ?? defaultValue;
    }
}