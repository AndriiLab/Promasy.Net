using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Promasy.Application.Security;
using Promasy.Modules.Auth.Dtos;
using Promasy.Modules.Auth.Helpers;
using Promasy.Modules.Auth.Interfaces;
using Promasy.Modules.Auth.Services;

namespace Promasy.Modules.Auth.UnitTests;

public class ServicesTests
{
    private const string Secret = "secret-secret-secret-secret-secret-secret";
    private readonly IEmployeesRepository _employees = Substitute.For<IEmployeesRepository>();
    private readonly IRefreshTokenRepository _tokens = Substitute.For<IRefreshTokenRepository>();
    private readonly HttpContextAccessor _accessor = new() { HttpContext = new DefaultHttpContext() };
    private readonly AuthService _auth;
    private readonly TokenService _tokenService;

    public ServicesTests()
    {
        _auth = new AuthService(_employees, _accessor);
        var settings = Substitute.For<IOptionsMonitor<TokenSettings>>();
        settings.CurrentValue.Returns(new TokenSettings { Secret = Secret, JwtValidityMinutes = 5, RefreshValidityMinutes = 60 });
        _tokenService = new TokenService(settings, _employees, _tokens);
        _employees.GetEmployeeClaimsByIdAsync(5).Returns([new Claim(ClaimTypes.Name, "5")]);
        _employees.GetEmployeeClaimsByIdAsync(99).Returns((Claim[]?)null);
    }

    [Fact]
    public async Task Correct_password_signs_the_employee_in()
    {
        _employees.GetEmployeeDataByUserNameAsync("user").Returns(new EmployeePasswordDto(5, PasswordHelper.Hash("password"), null));

        Assert.Equal(5, await _auth.AuthAsync("user", "password"));

        Assert.True(_accessor.HttpContext!.User.Identity!.IsAuthenticated);
        Assert.Equal("5", _accessor.HttpContext.User.Identity.Name);
        await _employees.DidNotReceiveWithAnyArgs().SetEmployeePasswordAsync(default, default!);
    }

    [Theory]
    [InlineData("user", "wrong")]
    [InlineData("unknown", "password")]
    public async Task Wrong_credentials_do_not_sign_in(string userName, string password)
    {
        _employees.GetEmployeeDataByUserNameAsync("user").Returns(new EmployeePasswordDto(5, PasswordHelper.Hash("password"), null));

        Assert.Null(await _auth.AuthAsync(userName, password));
        Assert.False(_accessor.HttpContext!.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task Legacy_password_is_hashed_again()
    {
        // the legacy format: SHA-256 of the password and the big-endian salt
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([.. "password"u8, 0, 0, 0, 0, 0, 0, 0, 1]));
        _employees.GetEmployeeDataByUserNameAsync("user").Returns(new EmployeePasswordDto(5, hash, 1));

        Assert.Equal(5, await _auth.AuthAsync("user", "password"));

        await _employees.Received(1).SetEmployeePasswordAsync(5, Arg.Is<string>(h => PasswordHelper.Validate("password", h, null)));
    }

    [Fact]
    public async Task Unknown_employee_does_not_become_the_user()
    {
        await _auth.SetUserContextAsync(99);

        Assert.False(_accessor.HttpContext!.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task User_can_be_set_without_a_request()
    {
        _accessor.HttpContext = null;

        await _auth.SetUserContextAsync(5);

        Assert.Null(_accessor.HttpContext);
    }

    [Fact]
    public async Task Generated_refresh_token_is_stored()
    {
        var tokens = await _tokenService.GenerateTokenAsync(5);

        Assert.Equal(5, _tokenService.GetEmployeeIdFromRefreshToken(tokens.RefreshToken));
        Assert.InRange(tokens.RefreshExpiryTime, DateTime.UtcNow.AddMinutes(59), DateTime.UtcNow.AddMinutes(61));
        await _tokens.Received(1).CreateAsync(tokens.RefreshToken, 5, tokens.RefreshExpiryTime);
    }

    [Fact]
    public async Task Refresh_replaces_the_token()
    {
        _tokens.UpdateAsync("old", Arg.Any<string>(), Arg.Any<DateTime>()).Returns(true);

        var tokens = await _tokenService.RefreshTokenAsync(5, "old");

        Assert.NotNull(tokens);
        Assert.Equal(5, TokenHelper.ValidateAndGetEmployeeId(tokens.RefreshToken, Secret));
        await _tokens.Received(1).UpdateAsync("old", tokens.RefreshToken, Arg.Any<DateTime>());
    }

    [Fact]
    public async Task Refused_refresh_returns_nothing()
    {
        Assert.Null(await _tokenService.RefreshTokenAsync(5, "old"));
        Assert.Null(await _tokenService.RefreshTokenAsync(99, "old"));
        await _tokens.Received(1).UpdateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>());
    }

    [Fact]
    public async Task Revoke_is_passed_to_the_repository()
    {
        await _tokenService.RevokeTokenAsync("token");

        await _tokens.Received(1).RevokeAsync("token");
    }
}
