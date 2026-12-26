using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Auth.Interfaces;

/// <summary>
/// Issues, refreshes and revokes the tokens of employees.
/// </summary>
internal interface ITokenService : IService
{
    /// <summary>
    /// Creates both tokens after a sign-in. The employee must exist.
    /// </summary>
    Task<UserTokens> GenerateTokenAsync(int employeeId);
    /// <summary>
    /// Returns the employee of a valid refresh token. It does not check whether the token is revoked.
    /// </summary>
    int? GetEmployeeIdFromRefreshToken(string? refreshToken);
    /// <summary>
    /// Replaces the refresh token, null when it cannot be used or the employee does not exist.
    /// </summary>
    Task<UserTokens?> RefreshTokenAsync(int userId, string refreshToken);
    /// <summary>
    /// Revokes the refresh token, so it cannot be used any more.
    /// </summary>
    Task RevokeTokenAsync(string refreshToken);
}

public record UserTokens(string Token, string RefreshToken, DateTime RefreshExpiryTime);