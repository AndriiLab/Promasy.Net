using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Organizations.Dtos;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface IDepartmentsRepository : IRepository
{
    /// <summary>
    /// Returns a page of the departments, filtered by the search text.
    /// </summary>
    Task<PagedResponse<DepartmentDto>> GetPagedListAsync(PagedRequest request);
    /// <summary>
    /// Returns the department, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<DepartmentDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the department. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a department with a default sub-department and returns its id.
    /// </summary>
    Task<int> CreateAsync(DepartmentDto item);
    /// <summary>
    /// Renames the department, which must exist. The organization is not changed.
    /// </summary>
    Task UpdateAsync(DepartmentDto item);
}