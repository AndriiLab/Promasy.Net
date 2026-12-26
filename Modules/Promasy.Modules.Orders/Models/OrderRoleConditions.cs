using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;

namespace Promasy.Modules.Orders.Models;

internal static class OrderRoleConditions
{
    /// <summary>
    /// Who may place an order on a finance sub-department.
    /// Applies to creating an order and to moving an existing one to another budget.
    /// </summary>
    public static readonly (RoleName Role, PermissionCondition Condition)[] Create =
        Enum.GetValues<RoleName>().Select(r =>
            (r, r switch
            {
                RoleName.User => PermissionCondition.SameSubDepartment,
                RoleName.HeadOfDepartment => PermissionCondition.SameDepartment,
                RoleName.PersonallyLiableEmployee => PermissionCondition.SameDepartment,
                _ => PermissionCondition.Allowed
            })).ToArray();
}
