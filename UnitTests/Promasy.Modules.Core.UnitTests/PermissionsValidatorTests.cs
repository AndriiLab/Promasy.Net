using FluentValidation.Results;
using Promasy.Application.Interfaces;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Validation;
using Promasy.Tests.Common;

namespace Promasy.Modules.Core.UnitTests;

public class PermissionsValidatorTests
{
    private const int ItemId = 42;
    private readonly FakeUserContext _user = new()
        { Id = 11, OrganizationId = 12, DepartmentId = 13, SubDepartmentId = 14, Roles = [RoleName.User] };
    private readonly IBulkRules _rules = Substitute.For<IBulkRules>();

    public interface IBulkRules : IPermissionRules, IPermissionRulesWithMultipleItems;

    private record Request(int Id) : IRequestWithPermissionValidation
    {
        public int GetId() => Id;
    }

    private record BulkRequest(int[] Ids) : IRequestWithMultiplePermissionValidation
    {
        public int GetId() => throw new NotSupportedException();
        public int[] GetIds() => Ids;
    }

    private class Validator<T>(IPermissionRules rules, IUserContext user)
        : AbstractPermissionsValidator<T>(rules, user, new KeyLocalizer<SharedResource>()) where T : IRequestWithPermissionValidation;

    [Theory]
    [InlineData(PermissionCondition.Allowed, true)]
    [InlineData(PermissionCondition.Forbidden, false)]
    public async Task Fixed_conditions_do_not_ask_the_rules(PermissionCondition condition, bool expected)
    {
        var result = await ValidateAsync(new Request(ItemId), (RoleName.User, condition));

        Assert.Equal(expected, result.IsValid);
        Assert.Empty(_rules.ReceivedCalls());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Each_condition_uses_its_own_rule_and_user_value(bool expected)
    {
        _rules.IsSameOrganizationAsync(ItemId, 12, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameDepartmentAsync(ItemId, 13, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameSubDepartmentAsync(ItemId, 14, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameUserAsync(ItemId, 11, Arg.Any<CancellationToken>()).Returns(expected);

        foreach (var condition in new[] { PermissionCondition.SameOrganization, PermissionCondition.SameDepartment, PermissionCondition.SameSubDepartment, PermissionCondition.SameUser })
        {
            _rules.ClearReceivedCalls();
            var result = await ValidateAsync(new Request(ItemId), (RoleName.User, condition));

            Assert.Equal(expected, result.IsValid);
            Assert.Equal($"Is{condition}Async", Assert.Single(_rules.ReceivedCalls()).GetMethodInfo().Name);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Bulk_request_checks_all_ids(bool expected)
    {
        int[] ids = [1, 2];
        _rules.IsSameOrganizationAsync(ids, 12, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameDepartmentAsync(ids, 13, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameSubDepartmentAsync(ids, 14, Arg.Any<CancellationToken>()).Returns(expected);
        _rules.IsSameUserAsync(ids, 11, Arg.Any<CancellationToken>()).Returns(expected);

        foreach (var condition in new[] { PermissionCondition.SameOrganization, PermissionCondition.SameDepartment, PermissionCondition.SameSubDepartment, PermissionCondition.SameUser })
        {
            Assert.Equal(expected, (await ValidateAsync(new BulkRequest(ids), (RoleName.User, condition))).IsValid);
        }
    }

    [Fact]
    public async Task Failure_has_the_forbidden_code()
    {
        var error = Assert.Single((await ValidateAsync(new Request(ItemId), (RoleName.User, PermissionCondition.Forbidden))).Errors);

        Assert.Equal("403", error.ErrorCode);
        Assert.Equal("Action not permitted", error.ErrorMessage);
    }

    [Fact]
    public async Task User_without_a_listed_role_is_refused()
    {
        Assert.False((await ValidateAsync(new Request(ItemId), (RoleName.Administrator, PermissionCondition.Allowed))).IsValid);
    }

    [Fact]
    public async Task Condition_of_the_most_privileged_role_is_used()
    {
        _user.Roles = [RoleName.User, RoleName.Administrator];

        var result = await ValidateAsync(new Request(ItemId),
            (RoleName.User, PermissionCondition.Forbidden), (RoleName.Administrator, PermissionCondition.Allowed));

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Role_conditions_are_required()
    {
        var validator = new Validator<Request>(_rules, _user);

        await Assert.ThrowsAsync<ArgumentNullException>(() => validator.ValidateAsync(new Request(ItemId), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Unknown_condition_throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ValidateAsync(new Request(ItemId), (RoleName.User, (PermissionCondition)99)));
    }

    private Task<ValidationResult> ValidateAsync<T>(T request, params (RoleName, PermissionCondition)[] conditions)
        where T : IRequestWithPermissionValidation
    {
        var validator = new Validator<T>(_rules, _user);
        validator.SetRoleConditions(conditions);
        return validator.ValidateAsync(request, TestContext.Current.CancellationToken);
    }
}
