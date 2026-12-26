using Promasy.Application.Interfaces;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IOrderRules : IRules<Order>, IPermissionRulesWithMultipleItems
{
    Task<bool> IsCpvCanBeUsedAsync(int cpvId, CancellationToken ct);
    Task<bool> IsFinanceSubDepartmentChangedAsync(int id, int financeSubDepartmentId, CancellationToken ct);
    Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, decimal total, OrderType type, CancellationToken ct);
    Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, int id, decimal total, OrderType type, CancellationToken ct);
}