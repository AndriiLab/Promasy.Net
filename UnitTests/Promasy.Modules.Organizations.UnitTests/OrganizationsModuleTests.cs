using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Core.Persistence;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Domain.Organizations;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Organizations.Dtos;
using Promasy.Modules.Organizations.Interfaces;
using Promasy.Modules.Organizations.Models;
using Promasy.Modules.Organizations.Repositories;
using Promasy.Tests.Common;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Organizations.UnitTests;

public class OrganizationsModuleTests : IAsyncLifetime
{
    private const string Departments = "/1/departments";
    private const string SubDepartments = "/1/departments/1/sub-departments";
    private static readonly UpdateOrganizationRequest Valid = new(1, "New name", "new@example.com", "87654321", "200", "201",
        "Poland", "02002", "Region", "City", 2, "Street", 17, "5", "6");

    private readonly SqliteDatabase _db = new();
    private ModuleTestHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await ModuleTestHost.StartAsync(new OrganizationsModule(), s => s
        .AddScoped<IOrganizationsRepository>(_ => new OrganizationsRepository(_db.Open()))
        .AddScoped<IOrganizationRules>(_ => new OrganizationsRepository(_db.Open()))
        .AddScoped<IDepartmentsRepository>(_ => new DepartmentsRepository(_db.Open()))
        .AddScoped<IDepartmentRules>(_ => new DepartmentsRepository(_db.Open()))
        .AddScoped<ISubDepartmentsRepository>(_ => new SubDepartmentsRepository(_db.Open()))
        .AddScoped<ISubDepartmentRules>(_ => new SubDepartmentsRepository(_db.Open())));

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        _db.Dispose();
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => _host.SendAsync(role, method, "/api/organizations" + url, body);

    private async Task<HttpStatusCode> GetStatusAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => (await SendAsync(method, url, body, role)).StatusCode;

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private async Task<string> GetNamesAsync(string url) => string.Join(",",
        (await ReadAsync(await SendAsync(HttpMethod.Get, url))).GetProperty("collection").EnumerateArray()
        .Select(i => i.GetProperty("name").GetString()));

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string property)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(property, (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }

    [Fact]
    public async Task Lists_contain_only_own_organization_and_are_searched()
    {
        Assert.Equal("Organization 1", await GetNamesAsync(""));
        Assert.Equal("", await GetNamesAsync("?search=2"));
        Assert.Equal("Department 1,Department 2", await GetNamesAsync(Departments));
        Assert.Equal("Department 2", await GetNamesAsync(Departments + "?search=MENT%202"));
        Assert.Equal("Sub-department 1,Sub-department 2", await GetNamesAsync(SubDepartments));
        Assert.Equal("Sub-department 2", await GetNamesAsync(SubDepartments + "?search=MENT%202"));
        Assert.Equal("Sub-department 3", await GetNamesAsync("/1/departments/2/sub-departments"));
        Assert.Equal("", await GetNamesAsync("/2/departments/3/sub-departments"));
    }

    [Theory]
    [InlineData("/1", HttpStatusCode.OK)]
    [InlineData("/2", HttpStatusCode.NotFound)]
    [InlineData("/1/departments/1", HttpStatusCode.OK)]
    [InlineData("/2/departments/3", HttpStatusCode.NotFound)]
    [InlineData("/1/departments/1/sub-departments/1", HttpStatusCode.OK)]
    [InlineData("/2/departments/3/sub-departments/4", HttpStatusCode.NotFound)]
    public async Task Items_of_other_organizations_are_not_found(string url, HttpStatusCode expected)
    {
        Assert.Equal(expected, await GetStatusAsync(HttpMethod.Get, url));
    }

    [Fact]
    public async Task Address_types_are_listed()
    {
        Assert.Equal(Enum.GetValues<CityType>().Length, (await ReadAsync(await SendAsync(HttpMethod.Get, "/all-city-types"))).GetArrayLength());
        Assert.Equal(Enum.GetValues<StreetType>().Length, (await ReadAsync(await SendAsync(HttpMethod.Get, "/all-street-types"))).GetArrayLength());
    }

    [Fact]
    public async Task Organization_is_updated_with_its_address()
    {
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, "/1", Valid));

        var stored = (await new OrganizationsRepository(_db.Open()).GetByIdAsync(1))!;
        Assert.Equal(new OrganizationDto(1, "New name", "new@example.com", "87654321", "200", "201", "Poland", "02002",
            "Region", "City", 2, "Street", 17, "5", "6", 1, "Last1 F.M.", stored.EditedDate), stored);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await GetStatusAsync(HttpMethod.Put, "/5", Valid));
    }

    public static TheoryData<string, UpdateOrganizationRequest> InvalidOrganizations => new()
    {
        { "Id", Valid with { Id = 2 } },
        { "Name", Valid with { Name = "" } },
        { "Name", Valid with { Name = Text(301) } },
        { "Email", Valid with { Email = "" } },
        { "Email", Valid with { Email = "text" } },
        { "Email", Valid with { Email = Text(300) + "@a.b" } },
        { "Edrpou", Valid with { Edrpou = "" } },
        { "Edrpou", Valid with { Edrpou = Text(21) } },
        { "PhoneNumber", Valid with { PhoneNumber = "" } },
        { "PhoneNumber", Valid with { PhoneNumber = Text(31) } },
        { "FaxNumber", Valid with { FaxNumber = Text(31) } },
        { "Country", Valid with { Country = "" } },
        { "Country", Valid with { Country = Text(101) } },
        { "PostalCode", Valid with { PostalCode = "" } },
        { "PostalCode", Valid with { PostalCode = Text(11) } },
        { "Region", Valid with { Region = "" } },
        { "Region", Valid with { Region = Text(101) } },
        { "City", Valid with { City = "" } },
        { "City", Valid with { City = Text(101) } },
        { "CityType", Valid with { CityType = 0 } },
        { "CityType", Valid with { CityType = 5 } },
        { "Street", Valid with { Street = "" } },
        { "Street", Valid with { Street = Text(101) } },
        { "StreetType", Valid with { StreetType = 0 } },
        { "StreetType", Valid with { StreetType = 99 } },
        { "BuildingNumber", Valid with { BuildingNumber = "" } },
        { "BuildingNumber", Valid with { BuildingNumber = Text(11) } },
        { "InternalNumber", Valid with { InternalNumber = Text(11) } }
    };

    /// <summary>
    /// Creation of organizations has no endpoint now, its validator must refuse the same values.
    /// </summary>
    [Theory]
    [MemberData(nameof(InvalidOrganizations))]
    public async Task Organization_is_validated(string property, UpdateOrganizationRequest request)
    {
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/{request.Id}", request), property);
        if (property != "Id")
        {
            Assert.Contains(property, (await ValidateCreateAsync(request)).Errors.Select(e => e.PropertyName));
        }
    }

    [Fact]
    public async Task Organization_can_be_created()
    {
        Assert.True((await ValidateCreateAsync(Valid with { StreetType = 1 })).IsValid);
        Assert.False((await ValidateCreateAsync(Valid with { Name = "ORGANIZATION 1" })).IsValid);

        var id = await new OrganizationsRepository(_db.Open()).CreateAsync(new OrganizationDto(0, "Third", "a@b.c", "1", "2", "3",
            "Country", "4", "Region", "City", 1, "Street", 2, "5", "6"));

        var stored = _db.Data.Use(c => c.Organizations.AsNoTracking().Include(o => o.Address).Single(o => o.Id == id));
        Assert.Equal(("Third", "a@b.c", "1", "2", "3"), (stored.Name, stored.Email, stored.Edrpou, stored.PhoneNumber, stored.FaxNumber));
        Assert.Equal((CityType.City, StreetType.Avenue, "5", "6"),
            (stored.Address.CityType, stored.Address.StreetType, stored.Address.BuildingNumber, stored.Address.InternalNumber));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-017")]
    public async Task New_organization_can_have_every_street_type()
    {
        foreach (var type in Enum.GetValues<StreetType>())
        {
            Assert.True((await ValidateCreateAsync(Valid with { StreetType = (int)type })).IsValid, type.ToString());
        }
    }

    private Task<FluentValidation.Results.ValidationResult> ValidateCreateAsync(UpdateOrganizationRequest r) =>
        new CreateOrganizationRequestValidator(new OrganizationsRepository(_db.Open()), new KeyLocalizer<SharedResource>()).ValidateAsync(
            new CreateOrganizationRequest(r.Name, r.Email, r.Edrpou, r.PhoneNumber, r.FaxNumber, r.Country, r.PostalCode,
                r.Region, r.City, r.CityType, r.Street, r.StreetType, r.BuildingNumber, r.InternalNumber),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task Organization_can_be_deleted()
    {
        var repository = new OrganizationsRepository(_db.Open());
        Assert.True(await repository.IsUsedAsync(1, TestContext.Current.CancellationToken));

        await repository.DeleteByIdAsync(99);
        await repository.DeleteByIdAsync(1);

        Assert.True(_db.Data.Find<Organization>(1)!.Deleted);
    }

    [Fact]
    public async Task New_department_has_a_default_sub_department()
    {
        var response = await SendAsync(HttpMethod.Post, Departments, new { name = "New", organizationId = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await ReadAsync(response)).GetProperty("id").GetInt32();
        Assert.Equal((1, "New"), (_db.Data.Find<Department>(id)!.OrganizationId, _db.Data.Find<Department>(id)!.Name));
        var subDepartment = _db.Data.Use(c => c.SubDepartments.AsNoTracking().Single(s => s.DepartmentId == id));
        Assert.Equal((SubDepartmentName.Default, 1), (subDepartment.Name, subDepartment.OrganizationId));
    }

    [Fact]
    public async Task New_sub_department_belongs_to_the_department()
    {
        // the name exists in another department
        var response = await SendAsync(HttpMethod.Post, SubDepartments, new { name = "Sub-department 3", departmentId = 1, organizationId = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = _db.Data.Find<SubDepartment>((await ReadAsync(response)).GetProperty("id").GetInt32())!;
        Assert.Equal((1, 1), (stored.DepartmentId, stored.OrganizationId));
    }

    [Fact]
    public async Task Names_are_validated()
    {
        foreach (var name in new[] { "", Text(PersistenceConstant.FieldMedium + 1), "DEPARTMENT 2" })
        {
            await AssertInvalidAsync(await SendAsync(HttpMethod.Post, Departments, new { name, organizationId = 1 }), "Name");
            await AssertInvalidAsync(await SendAsync(HttpMethod.Put, Departments + "/1", new { id = 1, name, organizationId = 1 }), "Name");
        }

        foreach (var name in new[] { "", Text(PersistenceConstant.FieldMedium + 1), "SUB-DEPARTMENT 2" })
        {
            await AssertInvalidAsync(await SendAsync(HttpMethod.Post, SubDepartments, new { name, departmentId = 1, organizationId = 1 }), "Name");
            await AssertInvalidAsync(await SendAsync(HttpMethod.Put, SubDepartments + "/1", new { id = 1, name, departmentId = 1 }), "Name");
        }
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-016")]
    public async Task Name_of_a_new_department_differs_from_all_others()
    {
        // the department has the same id as the organization
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, Departments, new { name = "Department 1", organizationId = 1 }), "Name");
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-018")]
    public async Task Sub_department_is_updated_only_through_its_department()
    {
        var response = await SendAsync(HttpMethod.Put, "/1/departments/2/sub-departments/1", new { id = 1, name = "Sub-department 2", departmentId = 2 });

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Items_are_renamed()
    {
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, Departments + "/1", new { id = 1, name = "A", organizationId = 1 }));
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, SubDepartments + "/1", new { id = 1, name = "B", departmentId = 1 }));

        Assert.Equal(("A", "B"), (_db.Data.Find<Department>(1)!.Name, _db.Data.Find<SubDepartment>(1)!.Name));
    }

    [Fact]
    public async Task Ids_must_match_the_route_and_exist()
    {
        foreach (var (method, url, body) in new (HttpMethod, string, object)[]
                 {
                     (HttpMethod.Post, "/5/departments", new { name = "A", organizationId = 1 }),
                     (HttpMethod.Put, "/5/departments/1", new { id = 1, name = "A", organizationId = 1 }),
                     (HttpMethod.Put, "/1/departments/2", new { id = 1, name = "A", organizationId = 1 }),
                     (HttpMethod.Post, "/5/departments/1/sub-departments", new { name = "A", departmentId = 1, organizationId = 1 }),
                     (HttpMethod.Post, "/1/departments/2/sub-departments", new { name = "A", departmentId = 1, organizationId = 1 }),
                     (HttpMethod.Put, "/1/departments/2/sub-departments/1", new { id = 1, name = "A", departmentId = 1 }),
                     (HttpMethod.Put, "/1/departments/1/sub-departments/2", new { id = 1, name = "A", departmentId = 1 })
                 })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, await GetStatusAsync(method, url, body));
        }

        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/2/departments", new { name = "A", organizationId = 2 }), "OrganizationId");
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/1/departments/3/sub-departments", new { name = "A", departmentId = 3, organizationId = 1 }), "DepartmentId");
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Put, "/1/departments/3", new { id = 3, name = "A", organizationId = 1 }));
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Put, SubDepartments + "/4", new { id = 4, name = "A", departmentId = 1 }));
    }

    [Fact]
    public async Task Only_unused_items_are_deleted()
    {
        Assert.Equal(HttpStatusCode.Conflict, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2"));
        Assert.Equal(HttpStatusCode.Conflict, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2/sub-departments/3"));

        _db.Data.Use(c => c.Employees.Single(e => e.Id == 3).SubDepartmentId = 1);
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2/sub-departments/3"));
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2"));

        Assert.True(_db.Data.Find<SubDepartment>(3)!.Deleted);
        Assert.True(_db.Data.Find<Department>(2)!.Deleted);
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2/sub-departments/3"));
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, "/1/departments/2"));
    }

    [Theory]
    [InlineData(RoleName.HeadOfDepartment)]
    [InlineData(RoleName.PersonallyLiableEmployee)]
    public async Task Head_manages_only_own_department(RoleName role)
    {
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, Departments + "/1", new { id = 1, name = "A", organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Put, Departments + "/2", new { id = 2, name = "B", organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Post, Departments, new { name = "C", organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Delete, Departments + "/1", null, role));

        Assert.Equal(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, SubDepartments, new { name = "A", departmentId = 1, organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, SubDepartments + "/2", new { id = 2, name = "B", departmentId = 1 }, role));
        const string other = "/1/departments/2/sub-departments";
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Post, other, new { name = "A", departmentId = 2, organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Put, other + "/3", new { id = 3, name = "B", departmentId = 2 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Delete, other + "/3", null, role));
    }

    [Theory]
    [InlineData(RoleName.Director)]
    [InlineData(RoleName.DeputyDirector)]
    public async Task Director_manages_only_own_organization(RoleName role)
    {
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, "/1", Valid, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Put, "/2", Valid with { Id = 2 }, role));
        Assert.Equal(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, Departments, new { name = "C", organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Post, "/2/departments", new { name = "C", organizationId = 2 }, role));
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, Departments + "/2", new { id = 2, name = "B", organizationId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Put, "/2/departments/3", new { id = 3, name = "B", organizationId = 2 }, role));
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, SubDepartments + "/2", new { id = 2, name = "B", departmentId = 1 }, role));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(HttpMethod.Delete, "/2/departments/3/sub-departments/4", null, role));
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void Permissions_depend_on_the_role(RoleName role)
    {
        PermissionCondition? everything = role switch
        {
            RoleName.Administrator => PermissionCondition.Allowed,
            RoleName.Director or RoleName.DeputyDirector => PermissionCondition.SameOrganization,
            _ => null
        };
        var department = role is RoleName.HeadOfDepartment or RoleName.PersonallyLiableEmployee ? PermissionCondition.SameDepartment : everything;
        var expected = new (string, PermissionAction, PermissionCondition?)[]
        {
            ("Department", PermissionAction.Create, everything),
            ("Department", PermissionAction.Update, department),
            ("Department", PermissionAction.Delete, everything),
            ("Organization", PermissionAction.Update, everything),
            ("Sub-department", PermissionAction.Create, department),
            ("Sub-department", PermissionAction.Update, department),
            ("Sub-department", PermissionAction.Delete, department)
        };

        Assert.Equal(expected.Where(p => p.Item3 is not null).Select(p => (p.Item1, p.Item2, p.Item3!.Value)),
            _host.GetPermissions(role).Select(p => (p.Key.Tag, p.Key.Action, p.Value)).Order());
    }

    public static TheoryData<RoleName> Roles => new(Enum.GetValues<RoleName>());

    [Fact]
    public async Task Lists_need_a_user()
    {
        _host.User.Authenticated = false;

        foreach (var url in new[] { "", "/1", Departments, Departments + "/1", SubDepartments, SubDepartments + "/1" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(HttpMethod.Get, url));
        }
    }

    [Fact]
    public async Task Conditions_without_a_meaning_are_not_supported()
    {
        var ct = TestContext.Current.CancellationToken;
        var organizations = new OrganizationsRepository(_db.Open());
        var departments = new DepartmentsRepository(_db.Open());
        var subDepartments = new SubDepartmentsRepository(_db.Open());

        await Assert.ThrowsAsync<NotSupportedException>(() => organizations.IsSameDepartmentAsync(1, 1, ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => organizations.IsSameSubDepartmentAsync(1, 1, ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => organizations.IsSameUserAsync(1, 1, ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => departments.IsSameSubDepartmentAsync(1, 1, ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => departments.IsSameUserAsync(1, 1, ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => subDepartments.IsSameUserAsync(1, 1, ct));
        Assert.True(await subDepartments.IsSameSubDepartmentAsync(1, 1, ct));
        Assert.False(await subDepartments.IsSameSubDepartmentAsync(1, 2, ct));
        Assert.True(await departments.IsNameUniqueAsync("New", ct));
        Assert.False(await departments.IsNameUniqueAsync("department 1", ct));
    }

    private static string Text(int length) => new('a', length);
}
