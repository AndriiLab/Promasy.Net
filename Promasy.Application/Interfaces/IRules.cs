using Promasy.Core.Persistence;

namespace Promasy.Application.Interfaces;

/// <summary>
/// Checks of an entity used by validators, also by those of other modules. Registered together with the module.
/// </summary>
public interface IRules<T> : IPermissionRules
    where T : IBaseEntity
{
    /// <summary>
    /// Checks that the entity exists, is not deleted and is visible to the current user.
    /// </summary>
    Task<bool> IsExistsAsync(int id, CancellationToken ct);
}

/// <summary>
/// Checks behind the permission conditions. What "same" means depends on the entity: some compare the entity itself,
/// others its creator and last modifier. Conditions which make no sense for an entity throw <see cref="NotSupportedException"/>.
/// </summary>
public interface IPermissionRules
{
    Task<bool> IsSameOrganizationAsync(int id, int userOrganizationId, CancellationToken ct);
    Task<bool> IsSameDepartmentAsync(int id, int userDepartmentId, CancellationToken ct);
    Task<bool> IsSameSubDepartmentAsync(int id, int userSubDepartmentId, CancellationToken ct);
    Task<bool> IsSameUserAsync(int id, int userId, CancellationToken ct);
}

/// <summary>
/// The same checks as in <see cref="IPermissionRules"/> for several entities, all of them must match.
/// An empty list and ids which do not exist pass, so validate them separately.
/// </summary>
public interface IPermissionRulesWithMultipleItems
{
    Task<bool> IsSameOrganizationAsync(int[] ids, int userOrganizationId, CancellationToken ct);
    Task<bool> IsSameDepartmentAsync(int[] ids, int userDepartmentId, CancellationToken ct);
    Task<bool> IsSameSubDepartmentAsync(int[] ids, int userSubDepartmentId, CancellationToken ct);
    Task<bool> IsSameUserAsync(int[] ids, int userId, CancellationToken ct);
}