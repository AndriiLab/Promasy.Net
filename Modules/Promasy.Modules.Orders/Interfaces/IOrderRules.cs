using Promasy.Application.Interfaces;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IOrderRules : IRules<Order>, IPermissionRulesWithMultipleItems
{
    /// <summary>
    /// Returns true for a CPV code which is detailed enough for an order: a terminal one or deeper than level 3.
    /// </summary>
    Task<bool> IsCpvCanBeUsedAsync(int cpvId, CancellationToken ct);
    /// <summary>
    /// Returns true when the order exists and is in another budget.
    /// </summary>
    Task<bool> IsFinanceSubDepartmentChangedAsync(int id, int financeSubDepartmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when the budget has the amount left for the type of orders.
    /// </summary>
    Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, decimal total, OrderType type, CancellationToken ct);
    /// <summary>
    /// Returns true when the order can have the new total. Its old total is available again if the budget and type stay.
    /// A total which has not grown is always allowed.
    /// </summary>
    Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, int id, decimal total, OrderType type, CancellationToken ct);
}