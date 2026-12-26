namespace Promasy.Modules.Core.Permissions;

/// <summary>
/// Actions which can be permitted. The frontend uses the same numbers.
/// </summary>
public enum PermissionAction
{
    None = 0,
    List = 1,
    Get = 2,
    Create = 3,
    Update = 4,
    Delete = 5,
    Merge = 6,
    Export = 7
}