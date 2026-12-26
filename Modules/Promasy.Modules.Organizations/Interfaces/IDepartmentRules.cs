using Promasy.Application.Interfaces;
using Promasy.Domain.Organizations;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface IDepartmentRules : IRules<Department>
{
    /// <summary>
    /// Returns true when no visible department has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, CancellationToken ct);
    /// <summary>
    /// Returns true when no visible department other than the one with the id has the name.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when the department has sub-departments, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}