using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Exceptions;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Serialization;

namespace Promasy.Tests.Common.Hosting;

/// <summary>
/// Runs the endpoints of one module in memory: routing, binding, authorization, validation and the exception middleware
/// are real, the services behind them are given by the test.
/// <para>
/// It does not use <see cref="ModuleExtensions.RegisterModule{TModule}"/>, which keeps the modules in a static list.
/// </para>
/// </summary>
public sealed class ModuleTestHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    /// <summary>The signed-in user. Requests are anonymous when it is not authenticated.</summary>
    public FakeUserContext User { get; }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    private ModuleTestHost(WebApplication app, FakeUserContext user)
    {
        _app = app;
        User = user;
        Client = app.GetTestClient();
    }

    /// <param name="module">module to map</param>
    /// <param name="configure">registers repositories, rules and services which the module needs</param>
    public static async Task<ModuleTestHost> StartAsync(IModule module, Action<IServiceCollection> configure)
    {
        var user = new FakeUserContext();
        // IDEs may run the tests with ASPNETCORE_ENVIRONMENT=Development, which validates all registrations, also those
        // which the test leaves out, and adds the developer exception page
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var services = builder.Services;
        services.Configure<JsonOptions>(o => o.SerializerOptions.Converters.Add(new DateOnlyConverter()));
        services.AddSingleton<IUserContext>(user);
        services.AddSingleton(user);
        services.AddSingleton(typeof(IStringLocalizer<>), typeof(KeyLocalizer<>));
        services.AddSingleton<IPermissionsServiceBuilder, PermissionsServiceBuilder>();
        services.AddSingleton<IPermissionsService>(s => s.GetRequiredService<IPermissionsServiceBuilder>().Build());
        services.AddValidatorsFromAssembly(typeof(PagedRequest).Assembly, includeInternalTypes: true);
        services.AddValidatorsFromAssembly(module.GetType().Assembly, includeInternalTypes: true);
        services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", null);
        services.AddAuthorization();
        configure(services);

        var app = builder.Build();
        app.UseMiddleware<PromasyExceptionHandlerMiddleware>();
        module.MapEndpoints(app);
        await app.StartAsync();
        return new ModuleTestHost(app, user);
    }

    /// <summary>
    /// Sends the request as a user with the given role.
    /// </summary>
    public Task<HttpResponseMessage> SendAsync(RoleName role, HttpMethod method, string url, object? body = null)
    {
        User.Roles = [role];
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType());
        }

        return Client.SendAsync(request);
    }

    /// <summary>
    /// Permission matrix registered by the module for the role.
    /// </summary>
    public Dictionary<(string Tag, PermissionAction Action), PermissionCondition> GetPermissions(RoleName role) =>
        Services.GetRequiredService<IPermissionsService>().GetPermissionForRoles([role])
            .ToDictionary(p => (p.Tag, p.Action), p => p.Condition);

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, FakeUserContext user) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!user.Authenticated)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = user.Roles.Select(r => new Claim(ClaimTypes.Role, ((int)r).ToString()));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
