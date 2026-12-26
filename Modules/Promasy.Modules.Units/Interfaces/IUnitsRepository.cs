using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Units.Dtos;

namespace Promasy.Modules.Units.Interfaces;

internal interface IUnitsRepository : IRepository
{
    /// <summary>
    /// Returns a page of the units of the organization, filtered by the search text.
    /// </summary>
    Task<PagedResponse<UnitDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the unit, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<UnitDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the unit. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a unit and returns its id.
    /// </summary>
    Task<int> CreateAsync(CreateUnitDto unit);
    /// <summary>
    /// Changes the unit, which must exist.
    /// </summary>
    Task UpdateAsync(UpdateUnitDto unit);
    /// <summary>
    /// Moves the orders from the sources to the target and deletes the sources.
    /// </summary>
    Task MergeAsync(int targetId, int[] sourceIds);
}