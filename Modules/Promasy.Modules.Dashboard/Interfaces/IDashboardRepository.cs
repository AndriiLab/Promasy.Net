using Promasy.Application.Interfaces;
using Promasy.Domain.Orders;
using Promasy.Modules.Dashboard.Dtos;

namespace Promasy.Modules.Dashboard.Interfaces;

internal interface IDashboardRepository : IRepository
{
    /// <summary>
    /// Counts the orders created in the year. The period is the last month, it is 0 for other years than the current one.
    /// </summary>
    Task<DashboardCountsDto<int>> GetOrdersCountAsync(int year);
    /// <summary>
    /// Returns what is left of the budgets for the type of orders and, as a negative number, what was spent in the last month.
    /// </summary>
    Task<DashboardCountsDto<decimal>> GetFundingLeftAsync(OrderType type, int year);
}