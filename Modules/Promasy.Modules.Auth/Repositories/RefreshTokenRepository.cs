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

        await using var trx = await _database.BeginTransactionAsync();
        // without it a token issued by a parallel login or refresh is not visible here and stays active
        await _database.AcquireLockAsync(DatabaseLock.RefreshTokens, userId);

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
        await trx.CommitAsync();
    }

    public async Task<bool> UpdateAsync(string oldToken, string newToken, DateTime newExpires)
    {
        await CleanupOldTokensAsync();

        var oldRt = await _database.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(rt => rt.Token == oldToken);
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
            await RevokeChainAsync(oldRt, TokenRevokeReason.Compromised);
            await _database.RefreshTokens
                .Where(rt => rt.Id == oldRt.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.ReasonRevoked, TokenRevokeReason.Compromised));

            return false;
        }
        
        await using var trx = await _database.BeginTransactionAsync();
        await _database.AcquireLockAsync(DatabaseLock.RefreshTokens, oldRt.EmployeeId);
        // a parallel refresh or login could have revoked the token while this request was waiting
        if (!await TryRevokeAsync(oldRt.Id, TokenRevokeReason.Replaced))
        {
            return false;
        }

        var newRt = new RefreshToken
        {
            Token = newToken,
            Expires = newExpires,
            CreatedByIp = _userContext.GetIpAddress() ?? string.Empty,
            EmployeeId = oldRt.EmployeeId
        };
        _database.RefreshTokens.Add(newRt);
        // the id is generated on save
        await _database.SaveChangesAsync();

        await _database.RefreshTokens
            .Where(rt => rt.Id == oldRt.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.ReplacedByTokenId, newRt.Id));
        await trx.CommitAsync();

        return true;
    }

    public async Task RevokeAsync(string token)
    {
        await CleanupOldTokensAsync();

        var rt = await _database.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == token);
        if (rt is null)
        {
            return;
        }

        await RevokeChainAsync(rt, TokenRevokeReason.Revoked);
    }

    /// <summary>
    /// Revokes the active token of the chain which starts with the given token. Only the last token of a chain
    /// can be active, the others were revoked when replaced.
    /// </summary>
    private async Task RevokeChainAsync(RefreshToken token, TokenRevokeReason reason)
    {
        var lastId = token.Id;
        while (true)
        {
            lastId = await GetLastReplacementIdAsync(lastId, token.EmployeeId);
            if (await TryRevokeAsync(lastId, reason))
            {
                return;
            }

            // the token could have been replaced by a parallel request after the chain was read
            var isReplaced = await _database.RefreshTokens
                .AnyAsync(rt => rt.Id == lastId && rt.ReplacedByTokenId != null);
            if (!isReplaced)
            {
                return;
            }
        }
    }

    private async Task<int> GetLastReplacementIdAsync(int id, int employeeId)
    {
        var replacements = await _database.RefreshTokens
            .Where(rt => rt.EmployeeId == employeeId && rt.ReplacedByTokenId != null)
            .Select(rt => new { rt.Id, ReplacedByTokenId = rt.ReplacedByTokenId!.Value })
            .ToDictionaryAsync(rt => rt.Id, rt => rt.ReplacedByTokenId);

        while (replacements.TryGetValue(id, out var nextId))
        {
            id = nextId;
        }

        return id;
    }

    /// <summary>
    /// Checks and revokes the token in one statement, so only one of the parallel requests succeeds.
    /// </summary>
    private async Task<bool> TryRevokeAsync(int id, TokenRevokeReason reason)
    {
        var now = DateTime.UtcNow;
        var ipAddress = _userContext.GetIpAddress();
        // nobody is signed in at logout with an expired access token
        var userId = _userContext.IsAuthenticated() ? _userContext.GetId() : (int?)null;

        var updated = await _database.RefreshTokens
            .Where(rt => rt.Id == id && rt.Revoked == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(rt => rt.Revoked, now)
                .SetProperty(rt => rt.ReasonRevoked, reason)
                .SetProperty(rt => rt.RevokedByIp, ipAddress)
                .SetProperty(rt => rt.ModifiedDate, now)
                .SetProperty(rt => rt.ModifierId, rt => userId ?? rt.ModifierId));

        return updated > 0;
    }

    // todo: rewrite to scheduled task
    private Task<int> CleanupOldTokensAsync()
    {
        return _database.RefreshTokens
            .Where(rt => rt.Expires < DateTime.UtcNow.AddDays(-14))
            .ExecuteDeleteAsync();
    }
}