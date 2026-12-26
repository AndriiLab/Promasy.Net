using Promasy.Domain.Employees;

namespace Promasy.Modules.Orders.Interfaces;

internal interface IEmployeeRules
{
    /// <summary>
    /// Returns true when the employee exists and has the role.
    /// </summary>
    Task<bool> IsExistsWithRoleAsync(int id, RoleName role, CancellationToken ct);
}