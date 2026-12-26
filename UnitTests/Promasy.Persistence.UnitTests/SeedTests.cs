using Microsoft.EntityFrameworkCore;
using Promasy.Application.Security;
using Promasy.Domain.Employees;
using Promasy.Domain.Organizations;
using Promasy.Persistence.Context;
using Promasy.Persistence.Seed;
using Promasy.Tests.Common.Database;

namespace Promasy.Persistence.UnitTests;

public class SeedTests : IDisposable
{
    private readonly SqliteDatabase _db = new(seed: false);

    public SeedTests() => _db.User.Authenticated = false;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void All_roles_are_created_once()
    {
        RoleSeed.EnsureRolesCreated(_db.OpenContext());
        RoleSeed.EnsureRolesCreated(_db.OpenContext());

        Assert.Equal(Enum.GetValues<RoleName>(), _db.OpenContext().Roles.Select(r => r.Name).ToList().Order());
    }

    [Fact]
    public void Only_missing_roles_are_added()
    {
        _db.Data.Use(c => c.Roles.Add(new Role(RoleName.Director)));

        RoleSeed.EnsureRolesCreated(_db.OpenContext());

        Assert.Equal(Enum.GetValues<RoleName>().Length, _db.OpenContext().Roles.Count());
    }

    [Fact]
    public void Default_organization_has_an_administrator_who_can_sign_in()
    {
        Seed(CreateSettings());

        var context = _db.OpenContext();
        var employee = context.Employees.Include(e => e.Roles)
            .Include(e => e.SubDepartment).ThenInclude(s => s.Department).ThenInclude(d => d.Organization).Single();
        Assert.Equal("admin", employee.UserName);
        Assert.True(PasswordHelper.Validate("password", employee.Password, employee.Salt));
        Assert.Equal([RoleName.Administrator], employee.Roles.Select(r => r.Name));
        Assert.Equal(("Org", "Dep", "Sub"), (employee.SubDepartment.Department.Organization.Name,
            employee.SubDepartment.Department.Name, employee.SubDepartment.Name));

        var organizationId = employee.SubDepartment.Department.OrganizationId;
        Assert.Equal((organizationId, organizationId), (employee.OrganizationId, employee.SubDepartment.OrganizationId));
        Assert.Equal((employee.Id, employee.Id, employee.Id, employee.Id), (employee.CreatorId, employee.SubDepartment.CreatorId,
            employee.SubDepartment.Department.CreatorId, employee.SubDepartment.Department.Organization.CreatorId));
    }

    [Fact]
    public void Second_start_adds_nothing()
    {
        Seed(CreateSettings());
        Seed(CreateSettings());

        AssertOneOfEach();
    }

    [Fact, Trait("Bug", "BUG-001")]
    public void Second_start_adds_nothing_when_the_username_has_capital_letters()
    {
        var settings = CreateSettings();
        settings.AdministratorUsername = "Admin";
        Seed(settings);
        Seed(settings);

        AssertOneOfEach();
    }

    [Fact]
    public void Second_start_keeps_an_administrator_who_was_moved()
    {
        Seed(CreateSettings());
        var id = _db.Data.Use(c =>
        {
            var employee = c.Employees.Include(e => e.SubDepartment).Single();
            employee.SubDepartment = new SubDepartment
            {
                Name = "Other", DepartmentId = employee.SubDepartment.DepartmentId, OrganizationId = employee.OrganizationId
            };
            return employee.Id;
        });

        Seed(CreateSettings());

        Assert.Equal((id, "Other"), _db.Data.Use(c => c.Employees.Select(e => new ValueTuple<int, string>(e.Id, e.SubDepartment.Name)).Single()));
    }

    [Fact]
    public void Disabled_seed_does_nothing()
    {
        Seed(new DefaultOrganizationSeedSettings { EnableSeedDefaults = false });

        Assert.Empty(_db.OpenContext().Organizations);
    }

    [Theory]
    [InlineData(nameof(DefaultOrganizationSeedSettings.Organization), "Organization name")]
    [InlineData(nameof(DefaultOrganizationSeedSettings.Department), "Department name")]
    [InlineData(nameof(DefaultOrganizationSeedSettings.SubDepartment), "SubDepartment name")]
    [InlineData(nameof(DefaultOrganizationSeedSettings.AdministratorUsername), "Administrator username")]
    [InlineData(nameof(DefaultOrganizationSeedSettings.AdministratorPassword), "Administrator password")]
    public void Every_setting_is_required(string property, string expectedMessage)
    {
        var settings = CreateSettings();
        typeof(DefaultOrganizationSeedSettings).GetProperty(property)!.SetValue(settings, " ");

        var exception = Assert.Throws<Exception>(() => Seed(settings));

        Assert.Contains(expectedMessage, exception.Message);
    }

    private static DefaultOrganizationSeedSettings CreateSettings() => new()
    {
        EnableSeedDefaults = true, Organization = "Org", Department = "Dep", SubDepartment = "Sub",
        AdministratorUsername = "admin", AdministratorPassword = "password"
    };

    private void Seed(DefaultOrganizationSeedSettings settings)
    {
        RoleSeed.EnsureRolesCreated(_db.OpenContext());
        OrganizationSeed.EnsureDefaultsCreated(_db.OpenContext(), settings);
    }

    private void AssertOneOfEach()
    {
        PromasyContext context = _db.OpenContext();
        Assert.Equal((1, 1, 1, 1), (context.Organizations.Count(), context.Departments.Count(),
            context.SubDepartments.Count(), context.Employees.Count()));
    }
}
