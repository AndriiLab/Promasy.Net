using Microsoft.EntityFrameworkCore;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;

namespace Promasy.Application.Helpers;

/// <summary>
/// Default permission checks by the author of an entity, for repositories which implement <see cref="IPermissionRules"/>.
/// Unknown and deleted entities do not pass the checks of a single id.
/// </summary>
public static class PermissionRulesRepositoryHelper
{
    /// <summary>
    /// Checks that the entity belongs to the organization.
    /// </summary>
    public static Task<bool> IsSameOrganizationAsync<TEntity>(IDatabase database, int id, int userOrganizationId,
        CancellationToken ct)
        where TEntity : class, IBaseEntity, IOrganizationAssociated
    {
        return GetQueryable<TEntity>(database)
            .AnyAsync(o => o.Id == id && o.OrganizationId == userOrganizationId, ct);
    }
    
    /// <summary>
    /// Checks that all entities belong to the organization. An empty list and ids which do not exist pass the check.
    /// </summary>
    public static Task<bool> IsSameOrganizationAsync<TEntity>(IDatabase database, int[] ids, int userOrganizationId,
        CancellationToken ct)
        where TEntity : class, IBaseEntity, IOrganizationAssociated
    {
        return GetQueryable<TEntity>(database)
            .Where(o => ids.Contains(o.Id))
            .AllAsync(o => o.OrganizationId == userOrganizationId, ct);
    }

    /// <summary>
    /// Checks that the entity was created or last modified by an employee of the department.
    /// </summary>
    public static Task<bool> IsSameDepartmentAsync<TEntity>(IDatabase database, int id, int userDepartmentId,
        CancellationToken ct)
        where TEntity : class, IBaseEntity, IOrganizationAssociated
    {
        var employees = database.Departments.AsNoTracking()
            .Where(s => s.Id == userDepartmentId)
            .SelectMany(s => s.SubDepartments)
            .SelectMany(s => s.Employees).Select(e => e.Id);
        return GetQueryable<TEntity>(database)
            .AnyAsync(
                o => o.Id == id && (employees.Contains(o.CreatorId) ||
                                    o.ModifierId.HasValue && employees.Contains(o.ModifierId.Value)), ct);
    }

    /// <summary>
    /// Checks that the entity was created or last modified by an employee of the sub-department.
    /// </summary>
    public static Task<bool> IsSameSubDepartmentAsync<TEntity>(IDatabase database, int id, int userSubDepartmentId,
        CancellationToken ct)
        where TEntity : class, IBaseEntity, IOrganizationAssociated
    {
        var employees = database.SubDepartments.AsNoTracking()
            .Where(s => s.Id == userSubDepartmentId)
            .SelectMany(s => s.Employees).Select(e => e.Id);
        return GetQueryable<TEntity>(database)
            .AnyAsync(
                o => o.Id == id && (employees.Contains(o.CreatorId) ||
                                    o.ModifierId.HasValue && employees.Contains(o.ModifierId.Value)), ct);
    }

    /// <summary>
    /// Checks that the entity was created or last modified by the user.
    /// </summary>
    public static Task<bool> IsSameUserAsync<TEntity>(IDatabase database, int id, int userId, CancellationToken ct)
        where TEntity : class, IBaseEntity
    {
        return GetQueryable<TEntity>(database)
            .AnyAsync(o => o.Id == id && (o.ModifierId == userId || o.CreatorId == userId), ct);
    }
    
    /// <summary>
    /// Checks that all entities were created or last modified by the user. An empty list and ids which do not exist pass the check.
    /// </summary>
    public static Task<bool> IsSameUserAsync<TEntity>(IDatabase database, int[] ids, int userId, CancellationToken ct)
        where TEntity : class, IBaseEntity
    {
        return GetQueryable<TEntity>(database)
            .Where(o => ids.Contains(o.Id))
            .AllAsync(o => o.ModifierId == userId || o.CreatorId == userId, ct);
    }

    private static IQueryable<TEntity> GetQueryable<TEntity>(IDatabase database)
        where TEntity : class, IBaseEntity
    {
        return ((IExtendedDatabase)database).GetDbSet<TEntity>().AsNoTracking();
    }
}