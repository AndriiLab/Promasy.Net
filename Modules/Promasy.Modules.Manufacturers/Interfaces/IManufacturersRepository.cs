using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Manufacturers.Dtos;

namespace Promasy.Modules.Manufacturers.Interfaces;

internal interface IManufacturersRepository : IRepository
{
    /// <summary>
    /// Returns a page of the manufacturers of the organization, filtered by the search text.
    /// </summary>
    Task<PagedResponse<ManufacturerDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the manufacturer, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<ManufacturerDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the manufacturer. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a manufacturer and returns its id.
    /// </summary>
    Task<int> CreateAsync(ManufacturerDto manufacturer);
    /// <summary>
    /// Changes the manufacturer, which must exist.
    /// </summary>
    Task UpdateAsync(ManufacturerDto manufacturer);
    /// <summary>
    /// Moves the orders from the sources to the target and deletes the sources.
    /// </summary>
    Task MergeAsync(int targetId, int[] sourceIds);
}