using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Employees.Interfaces;

internal interface IEmployeeRules : IRules<Employee>
{
    Task<bool> IsEmailUniqueAsync(string email, CancellationToken ct);
    Task<bool> IsEmailUniqueAsync(string email, int id, CancellationToken ct);
    Task<bool> IsPhoneUniqueAsync(string phone, CancellationToken ct);
    Task<bool> IsPhoneUniqueAsync(string phone, int id, CancellationToken ct);
    Task<bool> IsUserNameUniqueAsync(string userName, CancellationToken ct);
    bool CanHaveRoles(RoleName[] roles);
    Task<bool> CanHaveRolesAsync(RoleName[] roles, int id, CancellationToken ct);
    Task<bool> CanHaveSubDepartmentAsync(int subDepartmentId, int id, CancellationToken ct);
}