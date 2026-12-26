using System.Net;
using System.Net.Http.Json;
using System.Security;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Promasy.Application.Interfaces;
using Promasy.Core.Exceptions;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Exceptions;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.OpenApi;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Validation;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Core.UnitTests;

/// <summary>
/// Authorization, validation and exception handling of endpoints, checked with endpoints made for the tests.
/// </summary>
public class EndpointTests
{
    private readonly IPermissionRules _rules = Substitute.For<IPermissionRules>();

    public record ItemRequest(int Id, string? Name, DateOnly? Date = null) : IRequestWithPermissionValidation
    {
        public int GetId() => Id;
    }

    public record NotValidatedRequest : IRequestWithPermissionValidation
    {
        public int GetId() => 0;
    }

    public class ItemRequestValidator : AbstractPermissionsValidator<ItemRequest>
    {
        public ItemRequestValidator(IPermissionRules rules, IUserContext user, IStringLocalizer<SharedResource> localizer)
            : base(rules, user, localizer)
        {
            RuleFor(r => r.Name).NotEmpty();
            RuleFor(r => r.Name).NotEqual("used").WithErrorCode("409").WithMessage("Is used");
        }
    }

    private class TestModule(Action<WebApplication> map) : IModule
    {
        public string Tag => "Item";
        public string RoutePrefix => "/items";
        public IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration) => builder;

        public WebApplication MapEndpoints(WebApplication app)
        {
            map(app);
            return app;
        }
    }

    private Task<ModuleTestHost> StartAsync(Action<WebApplication> map) =>
        ModuleTestHost.StartAsync(new TestModule(map), s => s.AddSingleton(_rules));

    private Task<ModuleTestHost> StartWithItemAsync() => StartAsync(app => app
        .MapPost("/items", ([FromBody] ItemRequest r) => TypedResults.Ok(r.Name))
        .WithAuthorizationAndValidation<ItemRequest>(app, "Item", "Create item", PermissionAction.Create,
            (RoleName.Administrator, PermissionCondition.Allowed), (RoleName.User, PermissionCondition.SameUser)));

    [Fact]
    public async Task Valid_request_reaches_the_endpoint()
    {
        await using var host = await StartWithItemAsync();

        var response = await host.SendAsync(RoleName.Administrator, HttpMethod.Post, "/items", new ItemRequest(1, "a"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_request_is_unauthorized()
    {
        await using var host = await StartWithItemAsync();
        host.User.Authenticated = false;

        var response = await host.SendAsync(RoleName.Administrator, HttpMethod.Post, "/items", new ItemRequest(1, "a"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Role_without_permission_is_forbidden()
    {
        await using var host = await StartWithItemAsync();

        var response = await host.SendAsync(RoleName.Director, HttpMethod.Post, "/items", new ItemRequest(1, "a"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(_rules.ReceivedCalls());
    }

    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.Forbidden)]
    public async Task Condition_of_the_role_is_checked(bool isSameUser, HttpStatusCode expected)
    {
        await using var host = await StartWithItemAsync();
        _rules.IsSameUserAsync(7, host.User.Id, Arg.Any<CancellationToken>()).Returns(isSameUser);

        var response = await host.SendAsync(RoleName.User, HttpMethod.Post, "/items", new ItemRequest(7, "a"));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_request_returns_the_errors_by_property()
    {
        await using var host = await StartWithItemAsync();

        var response = await host.SendAsync(RoleName.Administrator, HttpMethod.Post, "/items", new ItemRequest(1, ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(["Name"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task Conflict_code_becomes_the_status()
    {
        await using var host = await StartWithItemAsync();

        var response = await host.SendAsync(RoleName.Administrator, HttpMethod.Post, "/items", new ItemRequest(1, "used"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal("Is used", problem!.Detail);
    }

    [Fact]
    public async Task Forbidden_goes_before_other_errors()
    {
        await using var host = await StartWithItemAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await host.SendAsync(RoleName.User, HttpMethod.Post, "/items", new ItemRequest(1, "used"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await host.SendAsync(RoleName.User, HttpMethod.Post, "/items", new ItemRequest(1, ""))).StatusCode);
    }

    [Theory]
    [InlineData("""{"id":1,"name":"a","date":"2025-02-28"}""", HttpStatusCode.OK)]
    [InlineData("""{"id":"x"}""", HttpStatusCode.BadRequest)]
    public async Task Body_is_parsed(string json, HttpStatusCode expected)
    {
        await using var host = await StartWithItemAsync();

        var response = await host.Client.PostAsync("/items", new StringContent(json, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory, Trait("Bug", "BUG-004")]
    [InlineData("\"2025-02-30\"")]
    [InlineData("\"\"")]
    [InlineData("5")]
    public async Task Wrong_date_in_the_body_is_a_bad_request(string date)
    {
        await using var host = await StartWithItemAsync();

        var response = await host.Client.PostAsync("/items",
            new StringContent($$"""{"id":1,"name":"a","date":{{date}}}""", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Permissions_are_registered_and_described()
    {
        await using var host = await StartWithItemAsync();

        Assert.Equal(PermissionCondition.Allowed, host.GetPermissions(RoleName.Administrator)[("Item", PermissionAction.Create)]);
        Assert.Equal(PermissionCondition.SameUser, host.GetPermissions(RoleName.User)[("Item", PermissionAction.Create)]);
        Assert.Empty(host.GetPermissions(RoleName.Director));
        var endpoint = Assert.Single(host.Services.GetRequiredService<EndpointDataSource>().Endpoints);
        Assert.Equal("Item|Create", endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal("Create item", endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal(["Item"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
    }

    [Fact]
    public async Task Without_conditions_every_role_is_allowed()
    {
        await using var host = await StartAsync(app =>
        {
            app.MapPost("/items", ([FromBody] ItemRequest r) => TypedResults.Ok())
                .WithAuthorizationAndValidation<ItemRequest>(app, "Item", "Create", PermissionAction.Create);
            app.MapGet("/items", () => TypedResults.Ok()).WithAuthorization(app, "Item", "List", PermissionAction.List);
        });

        foreach (var role in Enum.GetValues<RoleName>())
        {
            Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(role, HttpMethod.Post, "/items", new ItemRequest(1, "a"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(role, HttpMethod.Get, "/items")).StatusCode);
            Assert.All(host.GetPermissions(role).Values, c => Assert.Equal(PermissionCondition.Allowed, c));
        }
    }

    [Fact]
    public async Task WithAuthorization_allows_only_the_listed_roles()
    {
        await using var host = await StartAsync(app => app.MapGet("/items", () => TypedResults.Ok())
            .WithAuthorization(app, "Item", "List", PermissionAction.List, RoleName.Administrator, RoleName.Administrator));

        Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(RoleName.Administrator, HttpMethod.Get, "/items")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await host.SendAsync(RoleName.User, HttpMethod.Get, "/items")).StatusCode);
    }

    [Fact]
    public async Task Wrong_registration_stops_the_start()
    {
        await Assert.ThrowsAsync<ServiceException>(() => StartAsync(app => app.MapPost("/items", ([FromBody] NotValidatedRequest _) => 1)
            .WithAuthorizationAndValidation<NotValidatedRequest>(app, "Item", "Create", PermissionAction.Create)));
        await Assert.ThrowsAsync<SecurityException>(() => StartAsync(app => app.MapPost("/items", ([FromBody] ItemRequest _) => 1)
            .WithAuthorizationAndValidation<ItemRequest>(app, "Item", "Create", PermissionAction.Create,
                (RoleName.User, PermissionCondition.Allowed), (RoleName.User, PermissionCondition.SameUser))));
    }

    [Theory]
    [InlineData("/items?page=1&offset=5", HttpStatusCode.OK)]
    [InlineData("/items", HttpStatusCode.OK)]
    [InlineData("/items?page=0", HttpStatusCode.BadRequest)]
    public async Task WithValidator_checks_query_parameters(string url, HttpStatusCode expected)
    {
        await using var host = await StartAsync(app => app.MapGet("/items", ([AsParameters] PagedRequest r) => TypedResults.Ok(r))
            .WithValidator<PagedRequest>().WithApiDescription("Item", "GetItems", "Get items", "Description"));

        Assert.Equal(expected, (await host.SendAsync(RoleName.User, HttpMethod.Get, url)).StatusCode);
    }

    [Theory]
    [InlineData("api", 422, "Wrong id")]
    [InlineData("missing", 404, null)]
    [InlineData("service", 500, "No data")]
    [InlineData("repository", 500, "No funds")]
    public async Task Exceptions_become_responses(string type, int expectedStatus, string? expectedDetail)
    {
        await using var host = await StartAsync(app => app.MapGet("/items/{type}", (string type) =>
        {
            throw type switch
            {
                "api" => new ApiException("Wrong id"),
                "missing" => new ApiException(null, StatusCodes.Status404NotFound),
                "service" => new ServiceException("No data"),
                _ => new RepositoryException("No funds")
            };
        }));

        var response = await host.SendAsync(RoleName.User, HttpMethod.Get, $"/items/{type}");

        Assert.Equal(expectedStatus, (int)response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (expectedDetail is null)
        {
            Assert.Empty(body);
        }
        else
        {
            Assert.Contains($"\"detail\":\"{expectedDetail}\"", body);
        }
    }

    [Fact]
    public async Task Other_exceptions_are_not_handled()
    {
        await using var host = await StartAsync(app => app.MapGet("/items", int () => throw new InvalidOperationException("Secret")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => host.SendAsync(RoleName.User, HttpMethod.Get, "/items"));
    }
}
