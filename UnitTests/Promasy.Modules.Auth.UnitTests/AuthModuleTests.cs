using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Helpers;
using Promasy.Modules.Auth.Interfaces;
using Promasy.Modules.Auth.Models;
using Promasy.Modules.Auth.Services;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Auth.UnitTests;

public class AuthModuleTests : IAsyncLifetime
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly IAuthService _auth = Substitute.For<IAuthService>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private ModuleTestHost _host = null!;

    public async ValueTask InitializeAsync()
    {
        _host = await ModuleTestHost.StartAsync(new AuthModule(), s => s.AddSingleton(_auth).AddSingleton(_tokens));
        _host.User.Authenticated = false;
    }

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string? cookie = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"refresh_token={cookie}");
        }

        return _host.Client.SendAsync(request, Ct);
    }

    private static string? GetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.Single() : null;

    [Fact]
    public async Task Login_returns_the_token_and_sets_the_cookie()
    {
        _auth.AuthAsync("user", "password").Returns(5);
        _tokens.GenerateTokenAsync(5).Returns(new UserTokens("access", "refresh", DateTime.UtcNow.AddDays(1)));

        var response = await SendAsync(HttpMethod.Post, "/api/auth", body: new UserCredentialsRequest("user", "password"));

        Assert.Equal(new TokenResponse("access"), await response.Content.ReadFromJsonAsync<TokenResponse>(Ct));
        Assert.StartsWith("refresh_token=refresh;", GetCookie(response));
    }

    [Theory]
    [InlineData("user", "wrong", 422)]
    [InlineData("", "password", 400)]
    [InlineData("user", "", 400)]
    public async Task Wrong_credentials_are_refused(string user, string password, int expected)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth", body: new UserCredentialsRequest(user, password));

        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Null(GetCookie(response));
    }

    [Fact]
    public async Task Refresh_replaces_the_cookie()
    {
        _tokens.GetEmployeeIdFromRefreshToken("old").Returns(5);
        _tokens.RefreshTokenAsync(5, "old").Returns(new UserTokens("access", "new", DateTime.UtcNow.AddDays(1)));

        var response = await SendAsync(HttpMethod.Get, "/api/auth/refresh", "old");

        Assert.Equal(new TokenResponse("access"), await response.Content.ReadFromJsonAsync<TokenResponse>(Ct));
        Assert.StartsWith("refresh_token=new;", GetCookie(response));
        await _auth.Received(1).SetUserContextAsync(5);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    [InlineData("revoked")]
    public async Task Refresh_with_a_wrong_token_is_unauthorized(string? cookie)
    {
        _tokens.GetEmployeeIdFromRefreshToken("revoked").Returns(5);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/auth/refresh", cookie)).StatusCode);
    }

    [Fact]
    public async Task Revoke_uses_the_cookie_and_deletes_it()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/revoke", "token");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await _tokens.Received(1).RevokeTokenAsync("token");
        Assert.Contains("1970", GetCookie(response));
    }

    [Fact]
    public async Task Revoke_of_another_token_keeps_the_cookie()
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/revoke", "token", new RevokeTokenRequest("other"));

        await _tokens.Received(1).RevokeTokenAsync("other");
        Assert.Null(GetCookie(response));
    }

    [Fact]
    public async Task Revoke_without_a_token_does_nothing()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Post, "/api/auth/revoke")).StatusCode);
        await _tokens.DidNotReceiveWithAnyArgs().RevokeTokenAsync(default!);
    }

    [Fact]
    public async Task Permissions_are_returned_for_the_user()
    {
        _host.User.Authenticated = true;

        var response = await _host.SendAsync(RoleName.User, HttpMethod.Get, "/api/auth/permissions");

        Assert.Empty((await response.Content.ReadFromJsonAsync<PermissionsResponse>(Ct))!.Permissions);
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-009")]
    public async Task Permissions_need_a_user()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/auth/permissions")).StatusCode);
    }

    [Fact]
    public Task Token_is_accepted_by_the_registered_authentication() =>
        AssertTokenIsAcceptedAsync("secret-secret-secret-secret-secret-secret");

    [Fact(Explicit = true), Trait("Bug", "BUG-010")]
    public Task Token_is_accepted_when_the_secret_has_other_than_ascii_letters() =>
        AssertTokenIsAcceptedAsync("секрет-секрет-секрет-секрет-секрет-секрет");

    private static async Task AssertTokenIsAcceptedAsync(string secret)
    {
        await using var provider = Register(secret).BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

        var result = await options.TokenHandlers.Single().ValidateTokenAsync(
            TokenHelper.GenerateJwtToken([], secret, 5), options.TokenValidationParameters);

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal(secret, provider.GetRequiredService<IOptions<TokenSettings>>().Value.Secret);
    }

    [Fact]
    public void Settings_are_required()
    {
        Assert.Throws<ArgumentNullException>(() => Register(null));
    }

    private static IServiceCollection Register(string? secret)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            secret is null ? [] : new Dictionary<string, string?> { ["AuthToken:Secret"] = secret }).Build();
        return new AuthModule().RegisterServices(new ServiceCollection().AddLogging(), configuration);
    }
}
