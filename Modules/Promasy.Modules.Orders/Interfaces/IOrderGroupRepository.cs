using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Domain.Orders;
using Promasy.Modules.Orders.Dtos;

namespace Promasy.Modules.Orders.Interfaces;

/// <summary>
/// Groups of orders which are exported to one file.
/// </summary>
public interface IOrderGroupRepository : IRepository
{
    /// <summary>
    /// Creates a group with the orders and the employees who sign it. Returns the name of its future file.
    /// </summary>
    Task<string> CreateOrderGroupAsync(IEnumerable<int> orderIds, IEnumerable<(int, RoleName)> employeesWithRoles, FileType fileType);
    /// <summary>
    /// Finds a group by the name of its file, null when there is none.
    /// </summary>
    Task<OrderGroupDto?> GetOrderGroupByKeyAsync(string fileKey);
    /// <summary>
    /// Changes the status. Does nothing when the group does not exist.
    /// </summary>
    Task SetGroupStatusAsync(string fileKey, OrderGroupStatus status);
}

public enum FileType
{
    Pdf = 1,
}