using Promasy.Application.Interfaces;
using Promasy.Domain.Manufacturers;

namespace Promasy.Modules.Manufacturers.Interfaces;

internal interface IManufacturerRules : IRules<Manufacturer>, IPermissionRules
{
    /// <summary>
    /// Returns true when no manufacturer of the organization has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, CancellationToken ct);
    /// <summary>
    /// Returns true when no other manufacturer than the one with the id has the name.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when an order refers to the manufacturer, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}