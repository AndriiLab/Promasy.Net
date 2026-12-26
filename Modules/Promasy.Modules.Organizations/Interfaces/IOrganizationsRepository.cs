using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Organizations.Dtos;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface IOrganizationsRepository : IRepository
{
    /// <summary>
    /// Returns a page of the organizations, filtered by the search text.
    /// </summary>
    Task<PagedResponse<OrganizationShortDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the organization, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<OrganizationDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the organization. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates an organization with its address and returns its id.
    /// </summary>
    Task<int> CreateAsync(OrganizationDto item);
    /// <summary>
    /// Changes the organization and its address. It must exist.
    /// </summary>
    Task UpdateAsync(OrganizationDto item);
}