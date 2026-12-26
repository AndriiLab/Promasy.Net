using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Finances.Dtos;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.Interfaces;

public interface IFinanceSourcesRepository : IRepository
{
    /// <summary>
    /// Returns a page of the sources which start in the year of the request. Without <c>IncludeCalculatedAmounts</c> the left
    /// amounts are zero.
    /// </summary>
    Task<PagedResponse<FinanceSourceShortDto>> GetPagedListAsync(FinanceSourcesPagedRequest request);
    /// <summary>
    /// Returns the source with its unassigned and left amounts, null when it does not exist.
    /// </summary>
    Task<FinanceSourceDto?> GetByIdAsync(int id);
    /// <summary>
    /// Creates a source and returns its id.
    /// </summary>
    Task<int> CreateAsync(CreateFinanceSourceDto item);
    /// <summary>
    /// Changes the source. Does nothing when it does not exist.
    /// </summary>
    Task UpdateAsync(UpdateFinanceSourceDto item);
    /// <summary>
    /// Deletes the source with its budgets and their orders. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
}