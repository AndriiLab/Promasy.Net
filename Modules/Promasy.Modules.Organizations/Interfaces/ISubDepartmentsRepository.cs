using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Organizations.Dtos;

namespace Promasy.Modules.Organizations.Interfaces;

internal interface ISubDepartmentsRepository : IRepository
{
    /// <summary>
    /// Returns a page of the sub-departments, filtered by the search text.
    /// </summary>
    Task<PagedResponse<SubDepartmentDto>> GetPagedListAsync(int departmentId, PagedRequest request);
    /// <summary>
    /// Returns the sub-department, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<SubDepartmentDto?> GetByIdAsync(int id);
    /// <summary>
    /// Deletes the sub-department. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
    /// <summary>
    /// Creates a sub-department and returns its id.
    /// </summary>
    Task<int> CreateAsync(SubDepartmentDto item);
    /// <summary>
    /// Renames the sub-department, which must exist. The department is not changed.
    /// </summary>
    Task UpdateAsync(SubDepartmentDto item);
}