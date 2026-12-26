using Promasy.Modules.Core.Permissions;

namespace Promasy.Modules.Core.Responses;

/// <summary>
/// Condition under which the user can do the action.
/// </summary>
public record EndpointPermission(string Tag, PermissionAction Action, PermissionCondition Condition);