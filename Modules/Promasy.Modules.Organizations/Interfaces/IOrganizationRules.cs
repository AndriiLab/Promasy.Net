using Promasy.Application.Interfaces;
using Promasy.Domain.Organizations;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface IOrganizationRules : IRules<Organization>
{
    /// <summary>
    /// Returns true when no visible organization has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, CancellationToken ct);
    /// <summary>
    /// Returns true when no visible organization other than the one with the id has the name.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when a department belongs to the organization, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}