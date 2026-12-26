using Promasy.Modules.Core.Responses;
using Promasy.Modules.Employees.Dtos;
using Promasy.Modules.Employees.Models;

namespace Promasy.Modules.Employees.Interfaces;

internal interface IEmployeesRepository
{
    /// <summary>
    /// Returns a page of the employees, filtered by the search text, the roles and the sub-department or else the department.
    /// </summary>
    Task<PagedResponse<EmployeeShortDto>> GetPagedListAsync(EmployeesPagedRequest request);
    /// <summary>
    /// Returns the employee, or null when it does not exist or belongs to another organization.
    /// </summary>
    Task<EmployeeDto?> GetByIdAsync(int id);
    /// <summary>
    /// Creates an employee without a password and returns the id. The password must be set afterwards.
    /// </summary>
    Task<int> CreateAsync(CreateEmployeeDto employee);
    /// <summary>
    /// Changes the employee, but not the user name. Does nothing when the employee does not exist.
    /// </summary>
    Task UpdateAsync(UpdateEmployeeDto employee);
    /// <summary>
    /// Deletes the employee. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByIdAsync(int id);
}