using System.Collections.Immutable;
using Promasy.Core.Exceptions;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Responses;

namespace Promasy.Modules.Core.Permissions;

/// <summary>
/// Permissions of all endpoints, collected when the endpoints are mapped.
/// </summary>
public interface IPermissionsService
{
    /// <summary>
    /// Returns what a user with the roles can do. The least restrictive condition of the roles wins, forbidden actions are omitted.
    /// </summary>
    IReadOnlyCollection<EndpointPermission> GetPermissionForRoles(IReadOnlyCollection<RoleName> roleNames);
}

internal class PermissionsService : IPermissionsService
{
    private readonly ImmutableDictionary<(string Tag, PermissionAction Action), ImmutableDictionary<RoleName, PermissionCondition>> _dictionary;

    public PermissionsService(ImmutableDictionary<(string, PermissionAction), ImmutableDictionary<RoleName, PermissionCondition>> dictionary)
    {
        _dictionary = dictionary;
    }
    
    public IReadOnlyCollection<EndpointPermission> GetPermissionForRoles(IReadOnlyCollection<RoleName> roleNames)
    {
        return [
            .._dictionary.Select(kv =>
                {
                    var conditions = kv.Value
                        .Where(kv2 => roleNames.Contains(kv2.Key))
                        .Select(kv2 => kv2.Value)
                        .ToArray();

                    var condition = conditions.Length > 0 ? conditions.Min() : PermissionCondition.Forbidden;
                    return new EndpointPermission(kv.Key.Tag, kv.Key.Action, condition);
                })
                .Where(t => t.Condition > PermissionCondition.Forbidden)
        ];

    }
}

/// <summary>
/// Collects the permissions while endpoints are mapped.
/// </summary>
internal interface IPermissionsServiceBuilder
{
    /// <summary>
    /// Adds a permission of one role.
    /// </summary>
    /// <exception cref="Promasy.Core.Exceptions.ServiceException">The role already has a condition for the action, or the service is built.</exception>
    void AddPermission(string key, PermissionAction action, RoleName role, PermissionCondition condition);
    /// <summary>
    /// Creates the service. No permission can be added afterwards.
    /// </summary>
    IPermissionsService Build();
}


internal class PermissionsServiceBuilder : IPermissionsServiceBuilder
{
    private readonly Dictionary<(string, PermissionAction), Dictionary<RoleName, PermissionCondition>> _dictionary;
    private bool _isBuilt;

    public PermissionsServiceBuilder()
    {
        _dictionary = new Dictionary<(string, PermissionAction), Dictionary<RoleName, PermissionCondition>>();
        _isBuilt = false;
    }

    public void AddPermission(string key, PermissionAction action, RoleName role, PermissionCondition condition)
    {
        if (_isBuilt)
            throw new ServiceException($"{nameof(IPermissionsService)} is already build. New entries cannot be added");

        var combinedKey = (key, action);
        if (!_dictionary.ContainsKey(combinedKey))
            _dictionary[combinedKey] = new Dictionary<RoleName, PermissionCondition>();

        if (_dictionary[combinedKey].TryGetValue(role, out var value))
            throw new ServiceException($"{key}/{role} has already defined value {value}");

        _dictionary[combinedKey][role] = condition;
    }

    public IPermissionsService Build()
    {
        _isBuilt = true;
        return new PermissionsService(_dictionary
            .ToImmutableDictionary(kv => kv.Key,
                kv => kv.Value.ToImmutableDictionary()));
    }
}