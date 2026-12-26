using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Domain.Organizations;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Employees.Interfaces;
using Promasy.Modules.Employees.Models;
using Promasy.Modules.Employees.Repositories;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Employees.UnitTests;

public class EmployeesModuleTests : IAsyncLifetime
{
    private static readonly CreateEmployeeRequest New = new("Olha", "Ivanivna", "Koval", "Olha@Example.com", "+1", "+2",
        "Olha", "password", 1, [RoleName.User]);
    private static readonly UpdateEmployeeRequest Changed = new(2, "Olha", null, "Koval", "Olha@Example.com", "+1", "+2",
        2, [RoleName.User]);

    private readonly SqliteDatabase _db = new();
    private readonly IAuthService _auth = Substitute.For<IAuthService>();
    private ModuleTestHost _host = null!;

    public async ValueTask InitializeAsync()
    {
        var subDepartments = Substitute.For<IRules<SubDepartment>>();
        subDepartments.IsExistsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(c => c.Arg<int>() is >= 1 and <= 3);
        _host = await ModuleTestHost.StartAsync(new EmployeesModule(), s => s
            .AddSingleton(_auth)
            .AddSingleton(subDepartments)
            .AddScoped<IEmployeesRepository>(_ => Open())
            .AddScoped<IEmployeeRules>(_ => Open()));
    }

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        _db.Dispose();
    }

    private EmployeesRepository Open() => new(_host.User, _db.Open());

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator, int userId = 1)
    {
        _host.User.Id = _db.User.Id = userId;
        return _host.SendAsync(role, method, "/api/employees" + url, body);
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private async Task<string> GetIdsAsync(string url) => string.Join(",",
        (await ReadAsync(await SendAsync(HttpMethod.Get, url))).GetProperty("collection").EnumerateArray()
        .Select(i => i.GetProperty("id").GetInt32()));

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string property)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(property, (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }

    private Employee Get(int id) => _db.Data.Use(c => c.Employees.AsNoTracking().Include(e => e.Roles).Single(e => e.Id == id));

    [Theory]
    [InlineData("", "1,2,3")]
    [InlineData("?department=1", "1,2")]
    [InlineData("?department=3", "")]
    [InlineData("?department=2&sub-department=2", "2")]
    [InlineData("?roles=1", "1")]
    [InlineData("?roles=1&roles=10", "1,2,3")]
    [InlineData("?roles=2", "")]
    [InlineData("?search=FIRST2", "2")]
    [InlineData("?search=MIDDLE2", "2")]
    [InlineData("?search=LAST2", "2")]
    [InlineData("?search=USER2@", "2")]
    [InlineData("?search=80003", "3")]
    [InlineData("?search=reserve", "3")]
    [InlineData("?order=LastName&desc=true", "3,2,1")]
    public async Task List_is_filtered(string url, string expected)
    {
        _db.Data.Use(c => c.Employees.Single(e => e.Id == 3).ReservePhone = "reserve");

        Assert.Equal(expected, await GetIdsAsync(url));
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?offset=0")]
    [InlineData("?department=0")]
    [InlineData("?sub-department=0")]
    public async Task List_parameters_are_validated(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, url)).StatusCode);
    }

    [Fact]
    public async Task Employee_is_returned_with_the_place_of_work()
    {
        var item = await ReadAsync(await SendAsync(HttpMethod.Get, "/3"));

        Assert.Equal(("First3", "Organization 1", "Department 2", "Sub-department 3", 10),
            (item.GetProperty("firstName").GetString(), item.GetProperty("organization").GetString(),
                item.GetProperty("department").GetString(), item.GetProperty("subDepartment").GetString(),
                item.GetProperty("roles")[0].GetInt32()));
        Assert.False(item.TryGetProperty("password", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, "/4")).StatusCode);
    }

    [Fact]
    public async Task Created_employee_gets_the_password()
    {
        var response = await SendAsync(HttpMethod.Post, "", New);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var employee = Get((await ReadAsync(response)).GetProperty("id").GetInt32());
        Assert.Equal(("Olha", "Ivanivna", "Koval", "olha@example.com", "+1", "+2", "olha"),
            (employee.FirstName, employee.MiddleName, employee.LastName, employee.Email, employee.PrimaryPhone, employee.ReservePhone, employee.UserName));
        Assert.Equal((1, 1, RoleName.User), (employee.SubDepartmentId, employee.OrganizationId, employee.Roles.Single().Name));
        await _auth.Received(1).SetEmployeePasswordAsync(employee.Id, "password");
    }

    public static TheoryData<string, CreateEmployeeRequest> InvalidEmployees => new()
    {
        { "FirstName", New with { FirstName = "" } },
        { "FirstName", New with { FirstName = Text(101) } },
        { "MiddleName", New with { MiddleName = Text(101) } },
        { "LastName", New with { LastName = "" } },
        { "LastName", New with { LastName = Text(101) } },
        { "Email", New with { Email = "" } },
        { "Email", New with { Email = "text" } },
        { "Email", New with { Email = Text(100) + "@a.b" } },
        { "Email", New with { Email = "USER1@example.com" } },
        { "PrimaryPhone", New with { PrimaryPhone = "" } },
        { "PrimaryPhone", New with { PrimaryPhone = Text(31) } },
        { "PrimaryPhone", New with { PrimaryPhone = "+380001" } },
        { "PrimaryPhone", New with { PrimaryPhone = "reserve" } },
        { "ReservePhone", New with { ReservePhone = Text(31) } },
        { "SubDepartmentId", New with { SubDepartmentId = 4 } },
        { "Roles", New with { Roles = [] } },
        { "Roles", New with { Roles = [RoleName.User, RoleName.Director] } }
    };

    [Theory]
    [MemberData(nameof(InvalidEmployees))]
    public async Task Employee_is_validated(string property, CreateEmployeeRequest r)
    {
        _db.Data.Use(c => c.Employees.Single(e => e.Id == 3).ReservePhone = "reserve");

        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "", r), property);
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, "/2", new UpdateEmployeeRequest(2, r.FirstName, r.MiddleName,
            r.LastName, r.Email, r.PrimaryPhone, r.ReservePhone, r.SubDepartmentId, r.Roles)), property);
    }

    [Theory]
    [InlineData("UserName", "", "password")]
    [InlineData("UserName", null, "password")]
    [InlineData("UserName", "USER1", "password")]
    [InlineData("Password", "new", "")]
    [InlineData("Password", "new", "1234567")]
    public async Task User_name_and_password_are_validated(string property, string? userName, string password)
    {
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "", New with { UserName = userName!, Password = password }), property);
    }

    [Fact, Trait("Bug", "BUG-024")]
    public async Task User_name_is_unique_in_all_organizations()
    {
        // user4 works in the other organization, and the user name alone is used to sign in
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "", New with { UserName = "USER4" }), "UserName");
        Assert.ThrowsAny<DbUpdateException>(() => _db.Data.Use(c => c.Employees.Single(e => e.Id == 2).UserName = "user4"));

        _db.Data.Use(c => c.Employees.Single(e => e.Id == 4).Deleted = true);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, "", New with { UserName = "user4" })).StatusCode);
    }

    [Fact, Trait("Bug", "BUG-019")]
    public async Task Missing_roles_are_a_bad_request()
    {
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "", New with { Roles = null! }), "Roles");
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, "/2", Changed with { Roles = null! }), "Roles");
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, "/2", Changed with { Roles = null! }, RoleName.User, 2), "Roles");
    }

    [Fact]
    public async Task Administrator_changes_everything()
    {
        var response = await SendAsync(HttpMethod.Put, "/2", Changed with { SubDepartmentId = 3, Roles = [RoleName.Director] });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var employee = Get(2);
        Assert.Equal(("Olha", null, "Koval", "olha@example.com", "+1", "+2", 3, RoleName.Director),
            (employee.FirstName, employee.MiddleName, employee.LastName, employee.Email, employee.PrimaryPhone,
                employee.ReservePhone, employee.SubDepartmentId, employee.Roles.Single().Name));
        Assert.Equal("user2", employee.UserName);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(HttpMethod.Put, "/3", Changed)).StatusCode);
    }

    [Fact]
    public async Task User_changes_only_own_contacts()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await UpdateAsync(Changed)).StatusCode);
        Assert.Equal("Olha", Get(2).FirstName);

        Assert.Equal(HttpStatusCode.Forbidden, (await UpdateAsync(Changed with { Id = 3, SubDepartmentId = 3 })).StatusCode);
        await AssertInvalidAsync(await UpdateAsync(Changed with { SubDepartmentId = 3 }), "SubDepartmentId");
        await AssertInvalidAsync(await UpdateAsync(Changed with { Roles = [RoleName.Administrator] }), "Roles");

        Task<HttpResponseMessage> UpdateAsync(UpdateEmployeeRequest r) => SendAsync(HttpMethod.Put, $"/{r.Id}", r, RoleName.User, 2);
    }

    [Fact]
    public async Task Employee_keeps_the_role_or_becomes_a_user()
    {
        var id = _db.Data.AddEmployee(roles: RoleName.Director).Id;
        var request = Changed with { Id = id, SubDepartmentId = 1, Roles = [RoleName.Director] };

        Assert.Equal(HttpStatusCode.Accepted, (await SendAsync(HttpMethod.Put, $"/{id}", request, RoleName.Director, id)).StatusCode);
        Assert.Equal(RoleName.Director, Get(id).Roles.Single().Name);
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/{id}", request with { Roles = [RoleName.DeputyDirector] }, RoleName.Director, id), "Roles");
        Assert.Equal(HttpStatusCode.Accepted, (await SendAsync(HttpMethod.Put, $"/{id}", request with { Roles = [RoleName.User] }, RoleName.Director, id)).StatusCode);
        Assert.Equal(RoleName.User, Get(id).Roles.Single().Name);
    }

    [Fact]
    public void Only_administrator_gives_other_roles_than_user()
    {
        Assert.True(Open().CanHaveRoles([RoleName.Director]));
        _host.User.Roles = [RoleName.Director];
        Assert.False(Open().CanHaveRoles([RoleName.Director]));
        Assert.True(Open().CanHaveRoles([RoleName.User]));
    }

    [Fact, Trait("Bug", "BUG-020")]
    public async Task Administrator_gives_a_role_to_an_employee_without_roles()
    {
        var id = _db.Data.AddEmployee().Id;

        await SendAsync(HttpMethod.Put, $"/{id}", Changed with { Id = id });

        Assert.Equal([RoleName.User], Get(id).Roles.Select(r => r.Name));
    }

    [Fact, Trait("Bug", "BUG-020")]
    public async Task Employee_without_roles_cannot_choose_one()
    {
        var id = _db.Data.AddEmployee().Id;
        _host.User.Roles = [];

        Assert.False(await Open().CanHaveRolesAsync([RoleName.Administrator], id, TestContext.Current.CancellationToken));
    }

    [Fact, Trait("Bug", "BUG-021")]
    public async Task Missing_employee_cannot_be_updated()
    {
        Assert.False((await SendAsync(HttpMethod.Put, "/99", Changed with { Id = 99 })).IsSuccessStatusCode);
        Assert.False((await SendAsync(HttpMethod.Post, "/99/change-password", new PasswordChangeRequest("password", 99))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Only_administrator_creates_and_deletes()
    {
        foreach (var role in RoleNamesWithoutAdministrator)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Post, "", New, role)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Delete, "/1", null, role)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, "/2")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, "/2")).StatusCode);
        Assert.True(_db.Data.Find<Employee>(2)!.Deleted);
    }

    [Theory]
    [InlineData(RoleName.Administrator, 1, 2, "password", 202)]
    [InlineData(RoleName.User, 2, 2, "password", 202)]
    [InlineData(RoleName.User, 2, 3, "password", 403)]
    [InlineData(RoleName.Director, 2, 3, "password", 403)]
    [InlineData(RoleName.User, 2, 2, "1234567", 400)]
    public async Task Password_is_changed_by_the_employee_or_administrator(RoleName role, int userId, int id, string password, int expected)
    {
        var response = await SendAsync(HttpMethod.Post, $"/{id}/change-password", new PasswordChangeRequest(password, id), role, userId);

        Assert.Equal(expected, (int)response.StatusCode);
        await _auth.Received(expected == 202 ? 1 : 0).SetEmployeePasswordAsync(id, password);
        Assert.Equal(expected == 202 ? 422 : expected, (int)(await SendAsync(HttpMethod.Post, "/9/change-password",
            new PasswordChangeRequest(password, id), role, userId)).StatusCode);
    }

    [Fact, Trait("Bug", "BUG-022")]
    public async Task Password_has_the_same_limit_on_create_and_change()
    {
        var password = Text(200);

        var create = await SendAsync(HttpMethod.Post, "", New with { Password = password });
        var change = await SendAsync(HttpMethod.Post, "/2/change-password", new PasswordChangeRequest(password, 2));

        Assert.Equal(create.IsSuccessStatusCode, change.IsSuccessStatusCode);
    }

    [Fact]
    public void Permissions_depend_on_the_role()
    {
        Assert.Equal(
            [("Employee", PermissionAction.Create, PermissionCondition.Allowed), ("Employee", PermissionAction.Update, PermissionCondition.Allowed),
                ("Employee", PermissionAction.Delete, PermissionCondition.Allowed), ("Employee/Password", PermissionAction.Update, PermissionCondition.Allowed)],
            Read(RoleName.Administrator));
        foreach (var role in RoleNamesWithoutAdministrator)
        {
            Assert.Equal(
                [("Employee", PermissionAction.Update, PermissionCondition.SameUser), ("Employee/Password", PermissionAction.Update, PermissionCondition.SameUser)],
                Read(role));
        }

        IEnumerable<(string, PermissionAction, PermissionCondition)> Read(RoleName role) =>
            _host.GetPermissions(role).Select(p => (p.Key.Tag, p.Key.Action, p.Value)).Order();
    }

    [Fact]
    public async Task Rules_know_where_the_employee_works()
    {
        var ct = TestContext.Current.CancellationToken;

        Assert.True(await Open().IsExistsAsync(3, ct));
        Assert.False(await Open().IsExistsAsync(4, ct));
        Assert.True(await Open().IsSameDepartmentAsync(3, 2, ct));
        Assert.False(await Open().IsSameDepartmentAsync(3, 1, ct));
        Assert.True(await Open().IsSameSubDepartmentAsync(3, 3, ct));
        Assert.False(await Open().IsSameSubDepartmentAsync(3, 1, ct));
        Assert.True(await Open().IsSameOrganizationAsync(3, 1, ct));
        Assert.False(await Open().IsSameOrganizationAsync(3, 2, ct));
    }

    [Fact]
    public async Task Employees_are_visible_only_to_users()
    {
        _host.User.Authenticated = false;

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/1")).StatusCode);
    }

    private static IEnumerable<RoleName> RoleNamesWithoutAdministrator => Enum.GetValues<RoleName>().Where(r => r != RoleName.Administrator);

    private static string Text(int length) => new('a', length);
}
