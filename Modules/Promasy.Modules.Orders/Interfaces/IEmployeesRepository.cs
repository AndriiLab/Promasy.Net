using Promasy.Domain.Employees;
using Promasy.Modules.Orders.Dtos;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IEmployeesRepository
{
    /// <summary>
    /// Returns the employees with the given roles. The roles are not checked.
    /// </summary>
    Task<List<EmployeeDto>> GetByIdsAndRolesAsync(IEnumerable<(int, RoleName)> idRoles);
    /// <summary>
    /// Returns the employees of the department who have one of the roles.
    /// </summary>
    Task<List<EmployeeDto>> GetEmployeesForDepartmentIdAsync(int departmentId, params RoleName[] roles);
}