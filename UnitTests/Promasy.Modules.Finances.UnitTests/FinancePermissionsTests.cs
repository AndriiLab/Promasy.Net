using System.Net;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.UnitTests;

public class FinancePermissionsTests : FinancesTestBase
{
    public static TheoryData<RoleName> Roles => new(Enum.GetValues<RoleName>());

    [Theory]
    [MemberData(nameof(Roles))]
    public void Permissions_depend_on_the_role(RoleName role)
    {
        const string budget = "Finance_sub-department";
        var isLimited = role is RoleName.User or RoleName.PersonallyLiableEmployee or RoleName.HeadOfDepartment;
        var department = isLimited ? PermissionCondition.SameDepartment : PermissionCondition.Allowed;
        var expected = new List<(string, PermissionAction, PermissionCondition)>
        {
            ("Finance", PermissionAction.List, PermissionCondition.Allowed),
            ("Finance", PermissionAction.Get, role == RoleName.User ? PermissionCondition.SameSubDepartment : department),
            (budget, PermissionAction.List, department),
            (budget, PermissionAction.Get, department)
        };
        if (role is RoleName.Administrator or RoleName.ChiefAccountant or RoleName.ChiefEconomist)
        {
            foreach (var action in new[] { PermissionAction.Create, PermissionAction.Update, PermissionAction.Delete })
            {
                expected.Add(("Finance", action, PermissionCondition.Allowed));
                expected.Add((budget, action, PermissionCondition.Allowed));
            }
        }

        Assert.Equal(expected.Order(), Host.GetPermissions(role).Select(p => (p.Key.Tag, p.Key.Action, p.Value)).Order());
    }

    [Theory]
    [InlineData(RoleName.User, 1, HttpStatusCode.OK)]
    [InlineData(RoleName.User, 2, HttpStatusCode.Forbidden)]
    [InlineData(RoleName.HeadOfDepartment, 2, HttpStatusCode.OK)]
    [InlineData(RoleName.PersonallyLiableEmployee, 2, HttpStatusCode.OK)]
    [InlineData(RoleName.HeadOfDepartment, 3, HttpStatusCode.Forbidden)]
    [InlineData(RoleName.Director, 3, HttpStatusCode.OK)]
    public async Task Source_is_visible_to_those_who_have_a_budget(RoleName role, int subDepartmentWithBudget, HttpStatusCode expected)
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source, subDepartmentWithBudget);

        Assert.Equal(expected, await GetStatusAsync(HttpMethod.Get, $"/finances/{source}", role: role));
    }

    [Theory]
    [InlineData(RoleName.User)]
    [InlineData(RoleName.HeadOfDepartment)]
    public async Task Deleted_budget_gives_no_access(RoleName role)
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source);
        await SendAsync(HttpMethod.Delete, $"/finances/{source}/sub-departments/1");

        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Get, $"/finances/{source}", role: role));
    }

    [Theory]
    [InlineData(RoleName.User, 2, HttpStatusCode.OK)]
    [InlineData(RoleName.User, 3, HttpStatusCode.Forbidden)]
    [InlineData(RoleName.Director, 3, HttpStatusCode.OK)]
    public async Task Budgets_are_visible_in_the_department(RoleName role, int subDepartmentId, HttpStatusCode expected)
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source, subDepartmentId);

        Assert.Equal(expected, await GetStatusAsync(HttpMethod.Get, $"/finances/{source}/sub-departments/{subDepartmentId}", role: role));
        Assert.Equal(expected, await GetStatusAsync(HttpMethod.Get, $"/departments/1/sub-departments/{subDepartmentId}/finances", role: role));
    }

    [Theory]
    [InlineData(RoleName.User)]
    [InlineData(RoleName.Director)]
    public async Task Only_finance_roles_change_the_finances(RoleName role)
    {
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source).Id;

        foreach (var (method, url, body) in new (HttpMethod, string, object?)[]
                 {
                     (HttpMethod.Post, "", NewSource), (HttpMethod.Put, $"/{source}", ToUpdate(source, NewSource)), (HttpMethod.Delete, $"/{source}", null),
                     (HttpMethod.Post, $"/{source}/sub-departments", new CreateFinanceSubDepartmentRequest(source, 2, 0, 0, 0)),
                     (HttpMethod.Put, $"/{source}/sub-departments/1", new UpdateFinanceSubDepartmentRequest(id, source, 1, 0, 0, 0)),
                     (HttpMethod.Delete, $"/{source}/sub-departments/1", null)
                 })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(method, "/finances" + url, body, role));
        }
    }

    [Fact]
    public async Task Finances_are_visible_only_to_users()
    {
        Host.User.Authenticated = false;

        foreach (var url in new[] { "/finances", "/finances/1", "/finances/1/sub-departments", "/finances/1/sub-departments/1", "/departments/1/sub-departments/1/finances" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(HttpMethod.Get, url));
        }
    }

    [Fact]
    public async Task Rules_know_the_place_of_the_budget()
    {
        var ct = TestContext.Current.CancellationToken;
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source, 3, creatorId: 2).Id;

        Assert.Equal((true, false), (await OpenBudgets().IsSameOrganizationAsync(id, 1, ct), await OpenBudgets().IsSameOrganizationAsync(id, 2, ct)));
        Assert.Equal((true, false), (await OpenBudgets().IsSameDepartmentAsync(id, 2, ct), await OpenBudgets().IsSameDepartmentAsync(id, 1, ct)));
        Assert.Equal((true, false), (await OpenBudgets().IsSameSubDepartmentAsync(id, 3, ct), await OpenBudgets().IsSameSubDepartmentAsync(id, 1, ct)));
        Assert.Equal((true, false), (await OpenBudgets().IsSameUserAsync(id, 2, ct), await OpenBudgets().IsSameUserAsync(id, 1, ct)));
        Assert.Equal((true, false), (await OpenSources().IsSameOrganizationAsync(source, 1, ct), await OpenSources().IsSameOrganizationAsync(source, 2, ct)));
        Assert.Equal((true, false), (await OpenSources().IsSameUserAsync(source, 1, ct), await OpenSources().IsSameUserAsync(source, 2, ct)));
    }
}
