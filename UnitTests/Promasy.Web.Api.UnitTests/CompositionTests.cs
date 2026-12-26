using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Modules.Auth;
using Promasy.Modules.Core;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Cpv;
using Promasy.Modules.Dashboard;
using Promasy.Modules.Employees;
using Promasy.Modules.Files;
using Promasy.Modules.Finances;
using Promasy.Modules.Manufacturers;
using Promasy.Modules.Orders;
using Promasy.Modules.Organizations;
using Promasy.Modules.Suppliers;
using Promasy.Modules.Units;
using Promasy.Persistence;

namespace Promasy.Web.Api.UnitTests;

/// <summary>
/// All modules registered together as in <c>Program.cs</c>. Nothing connects to the database.
/// </summary>
public sealed class ApplicationFixture : IAsyncDisposable
{
    public WebApplication App { get; }

    public ApplicationFixture()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DatabaseConnection"] = "Host=localhost;Database=none",
            ["AuthToken:Secret"] = new string('s', 64),
            ["AuthToken:JwtValidityMinutes"] = "5",
            ["AuthToken:RefreshValidityMinutes"] = "10",
            ["CoreModule:QuestPdfLicenseType"] = "Community"
        });
        // finds services which cannot be created
        builder.Host.UseDefaultServiceProvider(o => (o.ValidateOnBuild, o.ValidateScopes) = (true, true));

        // the modules are kept in a static list, so they may be registered only once in this process
        builder.Services.AddPersistence(builder.Configuration)
            .RegisterModule<CoreModule>(builder.Configuration)
            .RegisterModule<AuthModule>(builder.Configuration)
            .RegisterModule<CpvModule>(builder.Configuration)
            .RegisterModule<DashboardModule>(builder.Configuration)
            .RegisterModule<FilesModule>(builder.Configuration)
            .RegisterModule<UnitsModule>(builder.Configuration)
            .RegisterModule<EmployeesModule>(builder.Configuration)
            .RegisterModule<ManufacturersModule>(builder.Configuration)
            .RegisterModule<SuppliersModule>(builder.Configuration)
            .RegisterModule<OrganizationsModule>(builder.Configuration)
            .RegisterModule<FinancesModule>(builder.Configuration)
            .RegisterModule<OrdersModule>(builder.Configuration)
            .AddLocalization(o => o.ResourcesPath = "Resources");

        App = builder.Build();
        App.MapEndpoints();
    }

    public IEnumerable<RouteEndpoint> Endpoints =>
        ((IEndpointRouteBuilder)App).DataSources.SelectMany(s => s.Endpoints).OfType<RouteEndpoint>();

    public ValueTask DisposeAsync() => App.DisposeAsync();
}

public class CompositionTests(ApplicationFixture fixture) : IClassFixture<ApplicationFixture>
{
    private static string NameOf(RouteEndpoint endpoint) =>
        $"{string.Join(",", endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)} /{endpoint.RoutePattern.RawText!.Trim('/')}";

    [Fact]
    public void Routes_are_unique()
    {
        // names of the parameters do not distinguish routes
        var routes = fixture.Endpoints.Select(e => Regex.Replace(NameOf(e), @"\{\w+", "{")).ToList();

        Assert.NotEmpty(routes);
        Assert.Equal(routes.Distinct().Order(), routes.Order());
    }

    /// <summary>A new endpoint without a role must be added here on purpose.</summary>
    [Fact]
    public void Only_known_endpoints_are_open()
    {
        Assert.Equal(
            [
                "GET /api/auth/permissions",
                "GET /api/auth/refresh",
                "GET /api/finances/all-fund-types",
                "GET /api/organizations/all-city-types",
                "GET /api/organizations/all-street-types",
                "POST /api/auth",
                "POST /api/auth/revoke"
            ],
            fixture.Endpoints
            .Where(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count == 0 || e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(NameOf).Order(StringComparer.Ordinal));
    }

    /// <summary>Endpoints which every signed-in user can call.</summary>
    [Fact]
    public void Only_known_endpoints_do_not_depend_on_the_role()
    {
        Assert.Equal(
            [
                "GET /api/cpv",
                "GET /api/cpv/{code}",
                "GET /api/dashboard/funding-left",
                "GET /api/dashboard/orders-count",
                "GET /api/employees",
                "GET /api/employees/{id:int}",
                "GET /api/finances/{financeId:int}/sub-departments",
                "GET /api/manufacturers",
                "GET /api/manufacturers/{id:int}",
                "GET /api/orders/reasons-for-supplier-choice",
                "GET /api/orders/reasons-for-supplier-choice/{id:int}",
                "GET /api/orders/suggestions",
                "GET /api/organizations",
                "GET /api/organizations/{id:int}",
                "GET /api/organizations/{organizationId:int}/departments",
                "GET /api/organizations/{organizationId:int}/departments/{departmentId:int}/sub-departments",
                "GET /api/organizations/{organizationId:int}/departments/{departmentId:int}/sub-departments/{id:int}",
                "GET /api/organizations/{organizationId:int}/departments/{id:int}",
                "GET /api/suppliers",
                "GET /api/suppliers/{id:int}",
                "GET /api/units",
                "GET /api/units/{id:int}"
            ],
            fixture.Endpoints
            .Where(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 &&
                        !e.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Any(p => p.Requirements.OfType<RolesAuthorizationRequirement>().Any()) && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(NameOf).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Administrator_can_do_everything_that_any_role_can()
    {
        var service = fixture.App.Services.GetRequiredService<IPermissionsService>();
        var administrator = service.GetPermissionForRoles([RoleName.Administrator]).ToDictionary(p => (p.Tag, p.Action), p => p.Condition);

        Assert.NotEmpty(administrator);
        foreach (var permission in Enum.GetValues<RoleName>().SelectMany(r => service.GetPermissionForRoles([r])))
        {
            Assert.True(administrator.TryGetValue((permission.Tag, permission.Action), out var condition), $"{permission.Tag} {permission.Action}");
            Assert.True(condition <= permission.Condition, $"{permission.Tag} {permission.Action}: {condition}, {permission.Condition}");
        }
    }

    /// <summary>
    /// For an employee with several roles the validators use the condition of the role with the smallest number, the matrix
    /// for the frontend uses the least restrictive one. They agree only while a smaller number means more rights.
    /// </summary>
    [Fact]
    public void Smaller_role_number_has_more_rights()
    {
        var service = fixture.App.Services.GetRequiredService<IPermissionsService>();
        var conditions = Enum.GetValues<RoleName>().Order().ToDictionary(r => r,
            r => service.GetPermissionForRoles([r]).ToDictionary(p => (p.Tag, p.Action), p => p.Condition));

        var conflicts = from a in conditions
            from b in conditions
            where a.Key < b.Key
            from permission in b.Value
            where a.Value.TryGetValue(permission.Key, out var condition) && condition > permission.Value
            select $"{permission.Key} {a.Key} {b.Key}";

        Assert.Equal([], conflicts);
    }

    [Theory]
    [InlineData("Name must be unique")]
    [InlineData("You cannot perform this action")]
    [InlineData("Insufficient funds for the order")]
    [InlineData("Director or deputy director must sign the orders")]
    [InlineData("Total cannot be less than the assigned amount")]
    [InlineData("Total cannot be less than the spent amount")]
    [InlineData("Item not exist")]
    [InlineData("Unit not exists")]
    public void Messages_are_translated(string text) => AssertTranslated(typeof(SharedResource), text);

    [Theory(Explicit = true), Trait("Bug", "BUG-037")]
    [InlineData("Manufacturer not exist")]
    [InlineData("Employee {0} not exist or not have Role {1}")]
    public void Every_message_is_translated(string text) => AssertTranslated(typeof(SharedResource), text);

    [Theory]
    [InlineData(typeof(RoleName))]
    [InlineData(typeof(FinanceFundType))]
    [InlineData(typeof(OrderStatus))]
    [InlineData(typeof(OrderType))]
    [InlineData(typeof(CityType))]
    [InlineData(typeof(StreetType))]
    public void Values_of_enums_are_translated(Type type)
    {
        Assert.All(Enum.GetNames(type), n => AssertTranslated(type, n));
    }

    private void AssertTranslated(Type resource, string text)
    {
        var localizer = fixture.App.Services.GetRequiredService<IStringLocalizerFactory>().Create(resource);

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("uk-UA");
        var translated = localizer[text];

        Assert.False(translated.ResourceNotFound, text);
        Assert.Matches(@"\p{IsCyrillic}", translated.Value);
    }
}
