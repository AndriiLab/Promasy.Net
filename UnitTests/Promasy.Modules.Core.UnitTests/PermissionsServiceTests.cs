using Promasy.Core.Exceptions;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Responses;

namespace Promasy.Modules.Core.UnitTests;

public class PermissionsServiceTests
{
    private readonly PermissionsServiceBuilder _builder = new();

    [Fact]
    public void Role_gets_its_own_condition()
    {
        _builder.AddPermission("Unit", PermissionAction.Update, RoleName.User, PermissionCondition.SameUser);
        _builder.AddPermission("Unit", PermissionAction.Update, RoleName.Administrator, PermissionCondition.Allowed);

        Assert.Equal([new EndpointPermission("Unit", PermissionAction.Update, PermissionCondition.SameUser)],
            _builder.Build().GetPermissionForRoles([RoleName.User]));
    }

    [Theory]
    [InlineData(PermissionCondition.Allowed, PermissionCondition.SameUser, PermissionCondition.Allowed)]
    [InlineData(PermissionCondition.SameUser, PermissionCondition.SameOrganization, PermissionCondition.SameOrganization)]
    [InlineData(PermissionCondition.SameSubDepartment, PermissionCondition.SameDepartment, PermissionCondition.SameDepartment)]
    public void Least_restrictive_condition_of_several_roles_wins(PermissionCondition user, PermissionCondition head, PermissionCondition expected)
    {
        _builder.AddPermission("Unit", PermissionAction.Update, RoleName.User, user);
        _builder.AddPermission("Unit", PermissionAction.Update, RoleName.HeadOfDepartment, head);

        var permission = Assert.Single(_builder.Build().GetPermissionForRoles([RoleName.User, RoleName.HeadOfDepartment]));

        Assert.Equal(expected, permission.Condition);
    }

    [Fact]
    public void Forbidden_and_missing_permissions_are_omitted()
    {
        _builder.AddPermission("Unit", PermissionAction.Update, RoleName.User, PermissionCondition.Forbidden);
        _builder.AddPermission("Unit", PermissionAction.Merge, RoleName.Administrator, PermissionCondition.Allowed);
        var service = _builder.Build();

        Assert.Empty(service.GetPermissionForRoles([RoleName.User]));
        Assert.Empty(service.GetPermissionForRoles([]));
    }

    [Fact]
    public void Same_action_of_different_tags_is_independent()
    {
        _builder.AddPermission("Unit", PermissionAction.Get, RoleName.User, PermissionCondition.Allowed);
        _builder.AddPermission("Order", PermissionAction.Get, RoleName.User, PermissionCondition.SameDepartment);

        Assert.Equal(2, _builder.Build().GetPermissionForRoles([RoleName.User]).Count);
    }

    [Fact]
    public void Duplicate_permission_is_refused()
    {
        _builder.AddPermission("Unit", PermissionAction.Get, RoleName.User, PermissionCondition.Allowed);

        Assert.Throws<ServiceException>(() =>
            _builder.AddPermission("Unit", PermissionAction.Get, RoleName.User, PermissionCondition.SameUser));
    }

    [Fact]
    public void Permission_cannot_be_added_after_build()
    {
        _builder.Build();

        Assert.Throws<ServiceException>(() =>
            _builder.AddPermission("Unit", PermissionAction.Get, RoleName.User, PermissionCondition.Allowed));
    }

    /// <summary>
    /// The least restrictive condition is found by its number, and the frontend uses the same numbers.
    /// </summary>
    [Fact]
    public void Conditions_and_actions_keep_their_numbers()
    {
        Assert.Equal(
            [PermissionCondition.Forbidden, PermissionCondition.Allowed, PermissionCondition.SameOrganization,
                PermissionCondition.SameDepartment, PermissionCondition.SameSubDepartment, PermissionCondition.SameUser],
            Enumerable.Range(0, 6).Select(n => (PermissionCondition)n));
        Assert.Equal(
            [PermissionAction.None, PermissionAction.List, PermissionAction.Get, PermissionAction.Create,
                PermissionAction.Update, PermissionAction.Delete, PermissionAction.Merge, PermissionAction.Export],
            Enumerable.Range(0, 8).Select(n => (PermissionAction)n));
    }
}
