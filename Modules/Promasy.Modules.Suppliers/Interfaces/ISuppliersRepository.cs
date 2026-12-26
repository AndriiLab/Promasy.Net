using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Suppliers.Dtos;

namespace Promasy.Modules.Suppliers.Interfaces;

internal interface ISuppliersRepository : IRepository
{
    /// <summary>
    /// Returns a page of the suppliers of the organization, filtered by the search text.
    /// </summary>
    Task<PagedResponse<SupplierDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the supplier, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<SupplierDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the supplier. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a supplier and returns its id.
    /// </summary>
    Task<int> CreateAsync(SupplierDto supplier);
    /// <summary>
    /// Changes the supplier, which must exist.
    /// </summary>
    Task UpdateAsync(SupplierDto unit);
    /// <summary>
    /// Moves the orders from the sources to the target and deletes the sources.
    /// </summary>
    Task MergeAsync(int targetId, int[] sourceIds);
}