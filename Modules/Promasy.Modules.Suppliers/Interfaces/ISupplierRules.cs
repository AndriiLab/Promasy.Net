using Promasy.Application.Interfaces;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Suppliers.Interfaces;

internal interface ISupplierRules : IRules<Supplier>
{
    /// <summary>
    /// Returns true when no supplier of the organization has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, CancellationToken ct);
    /// <summary>
    /// Returns true when no other supplier than the one with the id has the name.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when an order refers to the supplier, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}