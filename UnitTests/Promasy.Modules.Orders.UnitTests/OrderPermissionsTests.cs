using System.Net;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Orders.Models;

namespace Promasy.Modules.Orders.UnitTests;

public class OrderPermissionsTests : OrdersTestBase
{
    public static TheoryData<RoleName> Roles => new(Enum.GetValues<RoleName>());

    [Theory]
    [MemberData(nameof(Roles))]
    public void Permissions_depend_on_the_role(RoleName role)
    {
        var isHead = role is RoleName.HeadOfDepartment or RoleName.PersonallyLiableEmployee;
        var department = isHead || role == RoleName.User ? PermissionCondition.SameDepartment : PermissionCondition.Allowed;
        var change = role == RoleName.User ? PermissionCondition.SameUser : department;

        Assert.Equal(
            [
                ("Order", PermissionAction.List, department), ("Order", PermissionAction.Get, department),
                ("Order", PermissionAction.Create, role == RoleName.User ? PermissionCondition.SameSubDepartment : department),
                ("Order", PermissionAction.Update, change), ("Order", PermissionAction.Delete, change),
                ("Order/PDF", PermissionAction.Export, department)
            ],
            Host.GetPermissions(role).Where(p => p.Key.Tag.StartsWith("Order")).Select(p => (p.Key.Tag, p.Key.Action, p.Value)).Order());
    }

    [Theory]
    [InlineData(RoleName.User, 0, 201)]
    [InlineData(RoleName.User, 1, 403)]
    [InlineData(RoleName.HeadOfDepartment, 1, 201)]
    [InlineData(RoleName.HeadOfDepartment, 2, 403)]
    [InlineData(RoleName.PersonallyLiableEmployee, 2, 403)]
    [InlineData(RoleName.Director, 2, 201)]
    public async Task Order_is_created_only_on_an_own_budget(RoleName role, int budget, int expected)
    {
        Assert.Equal(expected, (int)await GetStatusAsync(HttpMethod.Post, "", NewOrder() with { FinanceSubDepartmentId = Budgets[budget] }, role));
    }

    /// <summary>The order of the user is in sub-department 1.</summary>
    [Theory]
    [InlineData(RoleName.User, 0, 202)]
    [InlineData(RoleName.User, 1, 403)]
    [InlineData(RoleName.HeadOfDepartment, 1, 202)]
    [InlineData(RoleName.HeadOfDepartment, 2, 403)]
    [InlineData(RoleName.Director, 2, 202)]
    public async Task Order_is_moved_only_to_an_own_budget(RoleName role, int budget, int expected)
    {
        var id = AddOrder(Budget);

        Assert.Equal(expected, (int)await GetStatusAsync(HttpMethod.Put, $"/{id}",
            ToUpdate(id, NewOrder() with { FinanceSubDepartmentId = Budgets[budget] }), role));
    }

    [Fact]
    public async Task Order_stays_editable_after_its_creator_has_moved()
    {
        var id = AddOrder(Budgets[2]);

        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, $"/{id}",
            ToUpdate(id, NewOrder() with { FinanceSubDepartmentId = Budgets[2] }), RoleName.User));
    }

    [Theory]
    [InlineData(RoleName.User, 0, 1, 200, 204)]
    [InlineData(RoleName.User, 0, 2, 200, 403)]
    [InlineData(RoleName.User, 2, 2, 403, 403)]
    [InlineData(RoleName.HeadOfDepartment, 1, 2, 200, 204)]
    [InlineData(RoleName.HeadOfDepartment, 2, 1, 403, 403)]
    [InlineData(RoleName.Director, 2, 2, 200, 204)]
    public async Task Order_is_read_in_the_department_and_deleted_by_its_creator(RoleName role, int budget, int creatorId, int read, int delete)
    {
        var id = AddOrder(Budgets[budget], creatorId: creatorId);

        Assert.Equal(read, (int)await GetStatusAsync(HttpMethod.Get, $"/{id}", null, role));
        Assert.Equal(delete, (int)await GetStatusAsync(HttpMethod.Delete, $"/{id}", null, role));
    }

    [Theory]
    [InlineData(RoleName.User, "?year=2025&department=1", 200)]
    [InlineData(RoleName.User, "?year=2025&department=2", 403)]
    [InlineData(RoleName.User, "?year=2025", 403)]
    [InlineData(RoleName.HeadOfDepartment, "?year=2025&department=2", 403)]
    [InlineData(RoleName.PersonallyLiableEmployee, "?year=2025&subDepartment=1", 403)]
    [InlineData(RoleName.Director, "?year=2025", 200)]
    public async Task List_is_limited_to_the_department(RoleName role, string query, int expected)
    {
        Assert.Equal(expected, (int)await GetStatusAsync(HttpMethod.Get, query, null, role));
    }

    [Fact]
    public async Task Export_needs_access_to_every_order()
    {
        var (own, foreign) = (AddOrder(Budgets[1]), AddOrder(Budgets[2]));
        var director = Db.Data.AddEmployee(roles: RoleName.Director).Id;

        Assert.Equal(HttpStatusCode.OK, await ExportAsync(own));
        Assert.Equal(HttpStatusCode.Forbidden, await ExportAsync(own, foreign));

        Task<HttpStatusCode> ExportAsync(params int[] ids) =>
            GetStatusAsync(HttpMethod.Post, "/export/pdf", new ExportToPdfRequest(ids, new() { [RoleName.Director] = director }), RoleName.User);
    }

    [Fact]
    public async Task Orders_are_visible_only_to_users()
    {
        Host.User.Authenticated = false;

        foreach (var url in new[] { "", "/1", "/suggestions?cat=a" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(HttpMethod.Get, url));
        }
    }

    [Fact]
    public async Task Rules_check_one_or_all_orders()
    {
        var ct = TestContext.Current.CancellationToken;
        var (first, second) = (AddOrder(Budgets[0]), AddOrder(Budgets[1], creatorId: 2));
        int[] both = [first, second];

        Assert.Equal((true, false), (await Open().IsSameOrganizationAsync(first, 1, ct), await Open().IsSameOrganizationAsync(first, 2, ct)));
        Assert.Equal((true, false), (await Open().IsSameSubDepartmentAsync(first, 1, ct), await Open().IsSameSubDepartmentAsync(first, 2, ct)));
        Assert.Equal((true, false), (await Open().IsSameOrganizationAsync(both, 1, ct), await Open().IsSameOrganizationAsync(both, 2, ct)));
        Assert.Equal((true, false), (await Open().IsSameDepartmentAsync(both, 1, ct), await Open().IsSameDepartmentAsync(both, 2, ct)));
        Assert.Equal((true, false), (await Open().IsSameSubDepartmentAsync([first], 1, ct), await Open().IsSameSubDepartmentAsync(both, 1, ct)));
        Assert.Equal((true, false), (await Open().IsSameUserAsync([first], 1, ct), await Open().IsSameUserAsync(both, 1, ct)));
    }
}
