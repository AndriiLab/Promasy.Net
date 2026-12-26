using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Orders.Dtos;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IReasonForSupplierChoiceRepository : IRepository
{
    /// <summary>
    /// Returns a page of the reasons of the organization, filtered by the search text.
    /// </summary>
    Task<PagedResponse<ReasonForSupplierChoiceDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the reason, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<ReasonForSupplierChoiceDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the reason. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a reason and returns its id.
    /// </summary>
    Task<int> CreateAsync(ReasonForSupplierChoiceDto unit);
    /// <summary>
    /// Changes the reason, which must exist.
    /// </summary>
    Task UpdateAsync(ReasonForSupplierChoiceDto unit);
    /// <summary>
    /// Moves the orders from the sources to the target and deletes the sources.
    /// </summary>
    Task MergeAsync(int targetId, int[] sourceIds);
}