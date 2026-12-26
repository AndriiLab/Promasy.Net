namespace Promasy.Modules.Core.Permissions;

/// <summary>
/// Request whose permission depends on an entity.
/// </summary>
public interface IRequestWithPermissionValidation
{
    /// <summary>
    /// Id which is given to the permission rules. Requests without an entity, such as most Create requests, throw
    /// <see cref="NotSupportedException"/>, so they can only use conditions which need no entity.
    /// </summary>
    int GetId();
}

/// <summary>
/// Request whose permission depends on several entities. All of them must be accessible.
/// </summary>
public interface IRequestWithMultiplePermissionValidation : IRequestWithPermissionValidation
{
    /// <summary>
    /// Ids which are given to the permission rules.
    /// </summary>
    int[] GetIds();
}