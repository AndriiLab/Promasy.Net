using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Employees.Interfaces;

internal interface IEmployeeRules : IRules<Employee>
{
    /// <summary>
    /// Returns true when no employee of the organization has the email in any case.
    /// </summary>
    Task<bool> IsEmailUniqueAsync(string email, CancellationToken ct);
    /// <summary>
    /// Returns true when no other employee has the email.
    /// </summary>
    Task<bool> IsEmailUniqueAsync(string email, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when no employee has the phone as the primary or the reserve one.
    /// </summary>
    Task<bool> IsPhoneUniqueAsync(string phone, CancellationToken ct);
    /// <summary>
    /// Returns true when no other employee has the phone.
    /// </summary>
    Task<bool> IsPhoneUniqueAsync(string phone, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when no employee of any organization has the user name in any case: it is the only thing used to sign in.
    /// </summary>
    Task<bool> IsUserNameUniqueAsync(string userName, CancellationToken ct);
    /// <summary>
    /// Returns true when the current user may give the roles to a new employee. Only an administrator gives others than User.
    /// </summary>
    bool CanHaveRoles(RoleName[] roles);
    /// <summary>
    /// Returns true when the current user may give the roles to the employee: an administrator gives any, others only keep
    /// some of the present roles or change them to User.
    /// </summary>
    Task<bool> CanHaveRolesAsync(RoleName[] roles, int id, CancellationToken ct);
    /// <summary>
    /// Returns true when the employee already works in the sub-department or the current user is an administrator.
    /// </summary>
    Task<bool> CanHaveSubDepartmentAsync(int subDepartmentId, int id, CancellationToken ct);
}