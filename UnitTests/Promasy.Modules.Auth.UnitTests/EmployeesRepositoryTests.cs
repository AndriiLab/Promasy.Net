using System.Security.Claims;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Repositories;
using Promasy.Modules.Auth.UserContext;
using Promasy.Tests.Common.Database;

namespace Promasy.Modules.Auth.UnitTests;

public class EmployeesRepositoryTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public EmployeesRepositoryTests() => _db.User.Authenticated = false;

    public void Dispose() => _db.Dispose();

    private EmployeesRepository Open() => new(_db.Open(), _db.User);

    [Fact]
    public async Task Employee_is_found_by_user_name_in_any_case()
    {
        Assert.Equal((2, "hash", null), Deconstruct(await Open().GetEmployeeDataByUserNameAsync("USER2")));
        Assert.Null(await Open().GetEmployeeDataByUserNameAsync("nobody"));

        static (int, string, long?) Deconstruct(Dtos.EmployeePasswordDto? d) => (d!.Id, d.PasswordHash, d.PasswordSalt);
    }

    [Fact]
    public async Task Deleted_employee_is_not_found()
    {
        _db.Data.Use(c => c.Employees.Single(e => e.Id == 2).Deleted = true);

        Assert.Null(await Open().GetEmployeeDataByUserNameAsync("user2"));
        Assert.Null(await Open().GetEmployeeClaimsByIdAsync(2));
    }

    [Fact]
    public async Task Claims_describe_the_employee()
    {
        var claims = (await Open().GetEmployeeClaimsByIdAsync(3))!.ToDictionary(c => c.Type, c => c.Value);

        Assert.Equal(new Dictionary<string, string>
        {
            [ClaimTypes.Name] = "3", [ClaimTypes.GivenName] = "First3", [PromasyClaims.MiddleName] = "Middle3",
            [ClaimTypes.Surname] = "Last3", [ClaimTypes.Email] = "user3@example.com",
            [PromasyClaims.Organization] = "Organization 1", [PromasyClaims.OrganizationId] = "1",
            [PromasyClaims.Department] = "Department 2", [PromasyClaims.DepartmentId] = "2",
            [PromasyClaims.SubDepartment] = "Sub-department 3", [PromasyClaims.SubDepartmentId] = "3",
            [ClaimTypes.Role] = "10"
        }, claims);
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-008")]
    public async Task Every_role_of_the_employee_is_in_the_claims()
    {
        var id = _db.Data.AddEmployee(roles: [RoleName.Director, RoleName.User]).Id;

        var principal = new ClaimsPrincipal(new ClaimsIdentity(await Open().GetEmployeeClaimsByIdAsync(id), "Bearer"));

        Assert.True(principal.IsInRole("2"));
        Assert.True(principal.IsInRole("10"));
    }

    [Fact]
    public async Task New_password_removes_the_legacy_salt()
    {
        _db.Data.Use(c => c.Employees.Single(e => e.Id == 2).Salt = 5);

        await Open().SetEmployeePasswordAsync(2, "new hash");
        await Open().SetEmployeePasswordAsync(99, "new hash");

        var employee = _db.Data.Find<Employee>(2)!;
        Assert.Equal(("new hash", null), (employee.Password, employee.Salt));
    }

    [Fact, Trait("Bug", "BUG-023")]
    public async Task New_password_ends_the_other_sessions()
    {
        var expires = DateTime.UtcNow.AddDays(1);
        _db.User.Authenticated = true;
        await OpenTokens().CreateAsync("token", 2, expires);
        await OpenTokens().CreateAsync("other", 3, expires);

        await Open().SetEmployeePasswordAsync(2, "new hash");

        Assert.False(await OpenTokens().UpdateAsync("token", "new token", expires));
        Assert.True(await OpenTokens().UpdateAsync("other", "new other", expires));

        RefreshTokenRepository OpenTokens() =>
            new(_db.Open(), _db.User, Microsoft.Extensions.Logging.Abstractions.NullLogger<RefreshTokenRepository>.Instance);
    }
}
