using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Orders.Dtos;
using Promasy.Modules.Orders.Models;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IOrdersRepository : IRepository
{
    /// <summary>
    /// Returns a page of the orders of one type with the spent amount of all pages. The left amount is given only for a finance
    /// source together with a department or sub-department.
    /// </summary>
    Task<OrderPagedResponse> GetPagedListAsync(OrdersPagedRequest request);
    /// <summary>
    /// Finds earlier orders of the organization by the description or catalogue number, to fill in a new one. Deleted units,
    /// manufacturers and suppliers do not hide them.
    /// </summary>
    Task<PagedResponse<OrderSuggestionDto>> GetOrderSuggestionsPagedListAsync(OrderSuggestionPagedRequest request);
    /// <summary>
    /// Returns the order, or null when it does not exist.
    /// </summary>
    Task<OrderDto?> GetByIdAsync(int id);
    /// <summary>
    /// Returns the existing orders with the ids.
    /// </summary>
    Task<List<OrderDto>> GetByIdsAsync(IEnumerable<int> ids);
    /// <summary>
    /// Creates an order with the status Created and returns its id.
    /// </summary>
    /// <exception cref="Promasy.Core.Exceptions.RepositoryException">The budget is exceeded, nothing is saved.</exception>
    Task<int> CreateAsync(CreateOrderDto item);
    /// <summary>
    /// Changes the order. Does nothing when it does not exist.
    /// </summary>
    /// <exception cref="Promasy.Core.Exceptions.RepositoryException">The budget is exceeded, nothing is saved.</exception>
    Task UpdateAsync(UpdateOrderDto item);
    /// <summary>
    /// Deletes the order with its statuses, so the money returns to the budget. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
}