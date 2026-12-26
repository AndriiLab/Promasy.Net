using Promasy.Application.Interfaces;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Finances.Interfaces;

internal interface IFinanceSourceRules : IRules<FinanceSource>
{
    /// <summary>
    /// Returns true when no source which starts in the year has the number in any case.
    /// </summary>
    Task<bool> IsNumberUniqueAsync(string number, int year, CancellationToken ct);
    /// <summary>
    /// Returns true when no other source which starts in the year has the number.
    /// </summary>
    Task<bool> IsNumberUniqueAsync(string number, int year, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when the new total of the source for the type of orders is not below its assigned amount.
    /// A total which has not been lowered is always allowed.
    /// </summary>
    Task<bool> CoversAssignedAmountAsync(int id, OrderType type, decimal total, CancellationToken ct);
}