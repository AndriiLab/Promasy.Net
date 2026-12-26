using System.Net;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Promasy.Application.Interfaces;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Exceptions;
using Promasy.Modules.Core.Extensions;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Serialization;

namespace Promasy.Modules.Core.UnitTests;

public class CoreModuleTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["CoreModule:QuestPdfLicenseType"] = "Community" }).Build();

    [Fact]
    public void Core_module_registers_permissions_and_settings()
    {
        var module = new CoreModule();
        using var provider = module.RegisterServices(new ServiceCollection(), Configuration).BuildServiceProvider();
        var builder = provider.GetRequiredService<IPermissionsServiceBuilder>();
        builder.AddPermission("Unit", PermissionAction.Get, Domain.Employees.RoleName.User, PermissionCondition.Allowed);

        Assert.Single(provider.GetRequiredService<IPermissionsService>().GetPermissionForRoles([Domain.Employees.RoleName.User]));
        Assert.Contains(provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions.Converters,
            c => c is DateOnlyConverter);
        Assert.Equal(QuestPDF.Infrastructure.LicenseType.Community, QuestPDF.Settings.License);
        Assert.Empty(module.Tag);
        Assert.Empty(module.RoutePrefix);
    }

    [Fact]
    public async Task RegisterModule_finds_internal_classes_by_convention_and_maps_the_module()
    {
        // Development would validate the other validators of this assembly, whose dependencies are not registered
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Services.RegisterModule<ConventionModule>(Configuration);
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.IsType<ConventionService>(services.GetRequiredService<IConventionService>());
        Assert.IsType<ConventionRepository>(services.GetRequiredService<IConventionRepository>());
        Assert.IsType<ConventionRepository>(services.GetRequiredService<IRules<Unit>>());
        Assert.IsType<ConventionRequestValidator>(services.GetRequiredService<IValidator<ConventionRequest>>());
        Assert.Same(services.GetRequiredService<IConventionService>(), services.GetRequiredService<IConventionService>());
        using var otherScope = app.Services.CreateScope();
        Assert.NotSame(services.GetRequiredService<IConventionService>(), otherScope.ServiceProvider.GetRequiredService<IConventionService>());
        Assert.Equal("registered", services.GetRequiredService<string>());

        app.MapEndpoints();
        Assert.Same(app, ConventionModule.MappedApp);
    }

    [Fact]
    public void Sub_module_route_continues_the_parent_route()
    {
        Assert.Equal("/api/parents/{id:int}/children", new ChildModule("/api/parents/{id:int}", "/children").RoutePrefix);
    }

    [Theory]
    [InlineData("10.0.0.1", "10.0.0.1")]
    [InlineData("::ffff:10.0.0.1", "10.0.0.1")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData(null, null)]
    public void Ip_address_is_the_remote_one(string? address, string? expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
        context.Request.Headers["X-Forwarded-For"] = "1.1.1.1";

        Assert.Equal(expected, context.GetIpAddress());
    }

    [Fact]
    public void Api_exception_is_unprocessable_entity_by_default()
    {
        Assert.Equal((422, ""), (new ApiException(null).StatusCode, new ApiException(null).Message));
        Assert.Equal((404, "text"), (new ApiException("text", 404).StatusCode, new ApiException("text", 404).Message));
    }

    [Fact]
    public void Date_is_serialized_without_time()
    {
        var options = new JsonSerializerOptions { Converters = { new DateOnlyConverter() } };
        var date = new DateOnly(2025, 3, 9);

        Assert.Equal("\"2025-03-09\"", JsonSerializer.Serialize(date, options));
        Assert.Equal(date, JsonSerializer.Deserialize<DateOnly>("\"2025-03-09\"", options));
        Assert.Equal("\"09.03.2025\"", JsonSerializer.Serialize(date,
            new JsonSerializerOptions { Converters = { new DateOnlyConverter("dd.MM.yyyy") } }));
    }

    private class ChildModule(string parent, string prefix) : SubModule(parent, prefix)
    {
        public override string Tag => "Child";
        public override IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration) => builder;
        public override WebApplication MapEndpoints(WebApplication app) => app;
    }
}

public class ConventionModule : IModule
{
    public static WebApplication? MappedApp { get; private set; }
    public string Tag => "Convention";
    public string RoutePrefix => "/convention";

    public IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration) =>
        builder.AddSingleton("registered");

    public WebApplication MapEndpoints(WebApplication app) => MappedApp = app;
}

internal interface IConventionService : IService;

internal class ConventionService : IConventionService;

internal interface IConventionRepository : IRepository;

internal class ConventionRepository : IConventionRepository, IRules<Unit>
{
    public Task<bool> IsExistsAsync(int id, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> IsSameOrganizationAsync(int id, int userOrganizationId, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> IsSameDepartmentAsync(int id, int userDepartmentId, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> IsSameSubDepartmentAsync(int id, int userSubDepartmentId, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> IsSameUserAsync(int id, int userId, CancellationToken ct) => Task.FromResult(true);
}

internal record ConventionRequest;

internal class ConventionRequestValidator : AbstractValidator<ConventionRequest>;
