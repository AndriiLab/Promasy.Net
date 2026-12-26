using Promasy.Application.Interfaces;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Finances.Interfaces;

/// <summary>
/// Rules of budgets, which are the parts of a finance source assigned to sub-departments.
/// </summary>
internal interface IFinanceSubDepartmentRules : IRules<FinanceSubDepartment>
{
    /// <summary>
    /// Returns true when the sub-department has no budget of the source yet.
    /// </summary>
    Task<bool> IsUniqueFinanceSubDepartmentAsync(int financeSourceId, int subDepartmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when the sub-department has no other budget of the source than the one with the id.
    /// </summary>
    Task<bool> IsUniqueFinanceSubDepartmentAsync(int id, int financeSourceId, int subDepartmentId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount.
    /// </summary>
    Task<bool> CanBeAssignedAsEquipmentAsync(decimal amount, int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount without the budget with the id.
    /// </summary>
    Task<bool> CanBeAssignedAsEquipmentAsync(decimal amount, int id, int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount.
    /// </summary>
    Task<bool> CanBeAssignedAsMaterialsAsync(decimal amount, int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount without the budget with the id.
    /// </summary>
    Task<bool> CanBeAssignedAsMaterialsAsync(decimal amount, int id, int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount.
    /// </summary>
    Task<bool> CanBeAssignedAsServicesAsync(decimal amount, int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the source has at least this unassigned amount without the budget with the id.
    /// </summary>
    Task<bool> CanBeAssignedAsServicesAsync(decimal amount, int id,  int financeSourceId, CancellationToken ct);
    /// <summary>
    /// Returns true when the new total of the budget for the type of orders is not below its spent amount.
    /// A total which has not been lowered is always allowed.
    /// </summary>
    Task<bool> CoversSpentAmountAsync(int id, OrderType type, decimal total, CancellationToken ct);
}