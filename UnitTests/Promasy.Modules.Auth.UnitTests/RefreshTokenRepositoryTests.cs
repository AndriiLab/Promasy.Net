using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Repositories;
using Promasy.Tests.Common.Database;

namespace Promasy.Modules.Auth.UnitTests;

/// <summary>
/// Parallel requests are not covered here, SQLite has no advisory locks.
/// </summary>
public class RefreshTokenRepositoryTests : IDisposable
{
    private static readonly DateTime Later = DateTime.UtcNow.AddDays(1);
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private RefreshTokenRepository Open() => new(_db.Open(), _db.User, NullLogger<RefreshTokenRepository>.Instance);

    private RefreshToken Get(string token) => _db.Data.Use(c => c.RefreshTokens.AsNoTracking().Single(t => t.Token == token));

    [Fact]
    public async Task New_token_is_active_and_revokes_the_previous_ones_of_the_employee()
    {
        await Open().CreateAsync("other", 2, Later);
        await Open().CreateAsync("first", 1, Later);
        await Open().CreateAsync("second", 1, Later);

        Assert.True(Get("second").IsActive());
        Assert.Equal((1, "127.0.0.1"), (Get("second").EmployeeId, Get("second").CreatedByIp));
        Assert.Equal((TokenRevokeReason.Revoked, "127.0.0.1", 1), (Get("first").ReasonRevoked, Get("first").RevokedByIp, Get("first").ModifierId));
        Assert.True(Get("other").IsActive());
    }

    [Fact]
    public async Task Refresh_links_the_old_token_to_the_new_one()
    {
        await Open().CreateAsync("first", 1, Later);

        Assert.True(await Open().UpdateAsync("first", "second", Later));

        Assert.Equal((TokenRevokeReason.Replaced, Get("second").Id), (Get("first").ReasonRevoked, Get("first").ReplacedByTokenId));
        Assert.True(Get("first").IsRevoked());
        Assert.True(Get("second").IsActive());
        Assert.Equal(1, Get("second").EmployeeId);
    }

    [Fact]
    public async Task Reuse_of_a_replaced_token_revokes_the_whole_chain()
    {
        await Open().CreateAsync("first", 1, Later);
        await Open().UpdateAsync("first", "second", Later);
        await Open().UpdateAsync("second", "third", Later);

        Assert.False(await Open().UpdateAsync("first", "stolen", Later));

        Assert.Equal(TokenRevokeReason.Compromised, Get("third").ReasonRevoked);
        Assert.Equal(TokenRevokeReason.Compromised, Get("first").ReasonRevoked);
        Assert.Equal(TokenRevokeReason.Replaced, Get("second").ReasonRevoked);
        Assert.False(await Open().UpdateAsync("third", "fourth", Later));
        Assert.Equal(3, _db.Data.Use(c => c.RefreshTokens.Count()));
    }

    [Fact]
    public async Task Unknown_and_expired_tokens_are_refused()
    {
        await Open().CreateAsync("expired", 1, DateTime.UtcNow.AddMinutes(-1));

        Assert.False(await Open().UpdateAsync("unknown", "new", Later));
        Assert.False(await Open().UpdateAsync("expired", "new", Later));
        Assert.Equal(1, _db.Data.Use(c => c.RefreshTokens.Count()));
    }

    [Fact]
    public async Task Revoke_works_also_without_a_user()
    {
        await Open().CreateAsync("first", 1, Later);
        await Open().UpdateAsync("first", "second", Later);
        _db.User.Authenticated = false;

        await Open().RevokeAsync("first");
        await Open().RevokeAsync("unknown");

        Assert.Equal(TokenRevokeReason.Revoked, Get("second").ReasonRevoked);
        Assert.Null(Get("second").ModifierId);
        Assert.Equal(TokenRevokeReason.Replaced, Get("first").ReasonRevoked);
    }

    [Fact]
    public async Task Tokens_expired_two_weeks_ago_are_removed()
    {
        await Open().CreateAsync("old", 1, DateTime.UtcNow.AddDays(-15));
        await Open().CreateAsync("recent", 1, DateTime.UtcNow.AddDays(-13));

        await Open().RevokeAsync("unknown");

        Assert.Equal(["recent"], _db.Data.Use(c => c.RefreshTokens.Select(t => t.Token).ToList()));
    }

    [Fact]
    public async Task Create_and_refresh_need_a_user()
    {
        await Open().CreateAsync("first", 1, Later);
        _db.User.Authenticated = false;

        await Assert.ThrowsAsync<NoNullAllowedException>(() => Open().CreateAsync("second", 1, Later));
        await Assert.ThrowsAsync<NoNullAllowedException>(() => Open().UpdateAsync("first", "second", Later));
    }
}
