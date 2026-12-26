using Promasy.Application.Interfaces;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IReasonForSupplierChoiceRules : IRules<ReasonForSupplierChoice>
{
    /// <summary>
    /// Returns true when no reason of the organization has the name in any case.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, CancellationToken ct);
    /// <summary>
    /// Returns true when no other reason than the one with the id has the name.
    /// </summary>
    Task<bool> IsNameUniqueAsync(string name, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when an order refers to the reason, so it must not be deleted.
    /// </summary>
    Task<bool> IsUsedAsync(int id, CancellationToken ct);
}