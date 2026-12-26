using System;
using Promasy.Core.Persistence;

namespace Promasy.Domain.Employees;

/// <summary>
/// Refresh token of an employee. It can be used once: a refresh revokes it and links it to its replacement.
/// </summary>
public class RefreshToken : IBaseEntity
{
    public int Id { get; set; }
    public string Token { get; set; }
    public DateTime Expires { get; set; }
    public string CreatedByIp { get; set; }

    public DateTime? Revoked { get; set; }
    public string? RevokedByIp { get; set; }
    public TokenRevokeReason? ReasonRevoked { get; set; }
    
    public int? ReplacedByTokenId { get; set; }
    public int EmployeeId { get; set; }
    
    public DateTime CreatedDate { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public int CreatorId { get; set; }
    public int? ModifierId { get; set; }

    public bool IsExpired() => DateTime.UtcNow >= Expires;
    public bool IsRevoked() => Revoked != null;
    public bool IsActive() => !IsRevoked() && !IsExpired();
}

/// <summary>
/// Why a refresh token is not active anymore. Compromised means that a revoked token was used again.
/// </summary>
public enum TokenRevokeReason
{
    Revoked = 1,
    Replaced = 2,
    Compromised = 3,
}