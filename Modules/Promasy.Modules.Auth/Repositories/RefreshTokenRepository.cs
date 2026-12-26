using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Interfaces;

namespace Promasy.Modules.Auth.Repositories;

internal class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IDatabase _database;
    private readonly IUserContext _userContext;
    private readonly ILogger<RefreshTokenRepository> _logger;

    public RefreshTokenRepository(IDatabase database, IUserContext userContext, ILogger<RefreshTokenRepository> logger)
    {
        _database = database;
        _userContext = userContext;
        _logger = logger;
    }

    public async Task CreateAsync(string token, int userId, DateTime expires)
    {
        if (!_userContext.IsAuthenticated())
        {
            throw new NoNullAllowedException("User context must be initialized");
        }

        await CleanupOldTokensAsync();

        await _database.RefreshTokens
            .Where(r => r.EmployeeId == userId)
            .Where(r => r.Revoked == null)
            .Where(r => r.Expires > DateTime.UtcNow)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Revoked, DateTime.UtcNow)
                .SetProperty(e => e.ModifierId, userId)
                .SetProperty(e => e.ModifiedDate, DateTime.UtcNow)
                .SetProperty(e => e.ReasonRevoked, TokenRevokeReason.Revoked)
                .SetProperty(e => e.RevokedByIp, _userContext.GetIpAddress())
            );
        
        var rt = new RefreshToken
        {
            Token = token,
            Expires = expires,
            CreatedByIp = _userContext.GetIpAddress() ?? string.Empty,
            EmployeeId = userId
        };
        _database.RefreshTokens.Add(rt);
        await _database.SaveChangesAsync();
    }

    public async Task<bool> UpdateAsync(string oldToken, string newToken, DateTime newExpires)
    {
        await CleanupOldTokensAsync();

        var oldRt = await _database.RefreshTokens.FirstOrDefaultAsync(rt => rt.Token == oldToken);
        if (oldRt is null || oldRt.IsExpired())
        {
            return false;
        }
        
        if (!_userContext.IsAuthenticated())
        {
            throw new NoNullAllowedException("User context must be initialized");
        }
        
        if (oldRt.IsRevoked())
        {
            _logger.LogWarning("Found compromised Refresh Token {Id} for user {UserId}", oldRt.Id, oldRt.EmployeeId);
            var lastToken = await GetLastReplacementAsync(oldRt);
            var compromisedTokens = lastToken?.IsActive() == true ? new[] { oldRt, lastToken } : new[] { oldRt };

            foreach (var t in compromisedTokens)
            {
                t.Revoked = DateTime.UtcNow;
                t.ReasonRevoked = TokenRevokeReason.Compromised;
                t.RevokedByIp = _userContext.GetIpAddress();
            }
                
            await _database.SaveChangesAsync();
            
            return false;
        }
        
        var rt = new RefreshToken
        {
            Token = newToken,
            Expires = newExpires,
            CreatedByIp = _userContext.GetIpAddress() ?? string.Empty,
            EmployeeId = oldRt.EmployeeId
        };
        await using var trx = await _database.BeginTransactionAsync();
        _database.RefreshTokens.Add(rt);
        // the id is generated on save
        await _database.SaveChangesAsync();

        oldRt.ReplacedByTokenId = rt.Id;
        oldRt.Revoked = DateTime.UtcNow;
        oldRt.ReasonRevoked = TokenRevokeReason.Replaced;
        oldRt.RevokedByIp = _userContext.GetIpAddress();
        await _database.SaveChangesAsync();
        await trx.CommitAsync();

        return true;
    }

    public async Task RevokeAsync(string token)
    {
        await CleanupOldTokensAsync();

        var rt = await _database.RefreshTokens
            .Where(t => t.Token == token)
            .FirstOrDefaultAsync();
        if (rt is null || !rt.IsActive())
        {
            return;
        }
        
        rt.Revoked = DateTime.UtcNow;
        rt.ReasonRevoked = TokenRevokeReason.Revoked;
        rt.RevokedByIp = _userContext.GetIpAddress();
        await _database.SaveChangesAsync();
    }

    /// <summary>
    /// Follows the chain of replaced tokens. Only its last token can be active, the others were revoked when replaced.
    /// </summary>
    private async Task<RefreshToken?> GetLastReplacementAsync(RefreshToken token)
    {
        if (token.ReplacedByTokenId is null)
        {
            return null;
        }

        var replacements = await _database.RefreshTokens
            .Where(rt => rt.EmployeeId == token.EmployeeId && rt.ReplacedByTokenId != null)
            .Select(rt => new { rt.Id, ReplacedByTokenId = rt.ReplacedByTokenId!.Value })
            .ToDictionaryAsync(rt => rt.Id, rt => rt.ReplacedByTokenId);

        var lastId = token.ReplacedByTokenId.Value;
        while (replacements.TryGetValue(lastId, out var nextId))
        {
            lastId = nextId;
        }

        return await _database.RefreshTokens.FirstOrDefaultAsync(rt => rt.Id == lastId);
    }

    // todo: rewrite to scheduled task
    private Task<int> CleanupOldTokensAsync()
    {
        return _database.RefreshTokens
            .Where(rt => rt.Expires < DateTime.UtcNow.AddDays(-14))
            .ExecuteDeleteAsync();
    }
}