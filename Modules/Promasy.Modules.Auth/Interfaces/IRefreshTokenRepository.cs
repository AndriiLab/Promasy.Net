using Promasy.Application.Interfaces;

namespace Promasy.Modules.Auth.Interfaces;

internal interface IRefreshTokenRepository : IRepository
{
    /// <summary>
    /// Stores a token and revokes the other active tokens of the employee.
    /// </summary>
    Task CreateAsync(string token, int userId, DateTime expires);
    /// <summary>
    /// Replaces an active token. Returns false when the token cannot be used. Reuse of a replaced token means that it was
    /// stolen, so all its successors are revoked.
    /// </summary>
    Task<bool> UpdateAsync(string oldToken, string newToken, DateTime newExpires);
    /// <summary>
    /// Revokes the token or its active successor. Does nothing for an unknown token.
    /// </summary>
    Task RevokeAsync(string token);
}