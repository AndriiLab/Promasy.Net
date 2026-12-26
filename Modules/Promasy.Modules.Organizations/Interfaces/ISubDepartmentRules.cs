using Promasy.Application.Interfaces;
using Promasy.Domain.Organizations;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface ISubDepartmentRules : IRules<SubDepartment>
{
    /// <summary>
    /// Returns true when the sub-department exists and belongs to the department.
    /// </summary>
    Task<bool> IsExistsAsync(int id, int departmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when no sub-department of the department has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int departmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when no other sub-department of the department has the name.
    /// </summary>
    /// <param name="name">name to check</param>
    /// <param name="id">sub-department which is skipped</param>
    /// <param name="departmentId">department to search in</param>
    Task<bool> IsNameUniqueAsync(string name, int id, int departmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when employees work in the sub-department, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}