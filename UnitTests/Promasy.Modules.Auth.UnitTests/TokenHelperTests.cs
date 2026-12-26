using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.Tokens;
using Promasy.Modules.Auth.Helpers;

namespace Promasy.Modules.Auth.UnitTests;

public class TokenHelperTests
{
    private const string Secret = "secret-secret-secret-secret-secret-secret";

    [Fact]
    public void Refresh_token_contains_the_employee()
    {
        Assert.Equal(5, TokenHelper.ValidateAndGetEmployeeId(TokenHelper.GenerateRefreshToken(5, Secret, 10), Secret));
    }

    [Fact]
    public void Refresh_tokens_of_the_same_second_differ()
    {
        Assert.NotEqual(TokenHelper.GenerateRefreshToken(5, Secret, 10), TokenHelper.GenerateRefreshToken(5, Secret, 10));
    }

    [Fact]
    public void Wrong_tokens_are_refused()
    {
        var token = TokenHelper.GenerateRefreshToken(5, Secret, 10);
        var accessToken = TokenHelper.GenerateJwtToken([new Claim(ClaimTypes.Name, "5")], Secret, 10);

        Assert.Null(TokenHelper.ValidateAndGetEmployeeId(null, Secret));
        Assert.Null(TokenHelper.ValidateAndGetEmployeeId("", Secret));
        Assert.Null(TokenHelper.ValidateAndGetEmployeeId("abc", Secret));
        Assert.Null(TokenHelper.ValidateAndGetEmployeeId(token, Secret + "x"));
        Assert.Null(TokenHelper.ValidateAndGetEmployeeId(accessToken, Secret));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(-1, null)]
    public void Expired_token_is_refused_without_a_tolerance(int expiresInMinutes, int? expected)
    {
        var handler = new JwtSecurityTokenHandler();
        var now = DateTime.UtcNow;
        var token = handler.WriteToken(handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("id", "5")]),
            NotBefore = now.AddMinutes(-10),
            IssuedAt = now.AddMinutes(-10),
            Expires = now.AddMinutes(expiresInMinutes),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.ASCII.GetBytes(Secret)), SecurityAlgorithms.HmacSha256Signature)
        }));

        Assert.Equal(expected, TokenHelper.ValidateAndGetEmployeeId(token, Secret));
    }

    [Fact]
    public void Access_token_has_the_claims_and_the_expiration()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(
            TokenHelper.GenerateJwtToken([new Claim(ClaimTypes.Name, "5"), new Claim(ClaimTypes.Role, "1")], Secret, 10));

        // the frontend reads these names
        Assert.Equal("5", token.Payload["unique_name"]);
        Assert.Equal("1", token.Payload["role"]);
        Assert.InRange(token.ValidTo, DateTime.UtcNow.AddMinutes(9), DateTime.UtcNow.AddMinutes(11));
    }

    [Fact]
    public void Cookie_is_protected()
    {
        var context = new DefaultHttpContext();

        RefreshTokenCookieHelper.SetCookie(context.Response, "abc", new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var cookie = context.Response.Headers.SetCookie.ToString();
        Assert.StartsWith("refresh_token=abc;", cookie);
        Assert.Contains("expires=Tue, 01 Jan 2030", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public void Cookie_can_be_deleted_and_read()
    {
        var context = new DefaultHttpContext();
        RefreshTokenCookieHelper.DeleteCookie(context.Response);
        Assert.Contains("expires=Thu, 01 Jan 1970", context.Response.Headers.SetCookie.ToString());

        Assert.Null(RefreshTokenCookieHelper.GetFromCookie(context.Request));
        context.Request.Headers.Cookie = "refresh_token=abc";
        Assert.Equal("abc", RefreshTokenCookieHelper.GetFromCookie(context.Request));
    }
}
