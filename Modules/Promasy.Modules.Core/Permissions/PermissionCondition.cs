namespace Promasy.Modules.Core.Permissions;

/// <summary>
/// Conditions of a permission, from the least to the most restrictive one after <c>Forbidden</c>. The order matters:
/// the smallest number wins for a user with several roles. The frontend uses the same numbers.
/// </summary>
public enum PermissionCondition
{
    Forbidden = 0,
    Allowed = 1,
    SameOrganization = 2,
    SameDepartment = 3,
    SameSubDepartment = 4,
    SameUser = 5
}