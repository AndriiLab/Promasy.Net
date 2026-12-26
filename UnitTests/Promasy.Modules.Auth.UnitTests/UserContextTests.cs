using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Extensions;
using Promasy.Modules.Auth.UserContext;

namespace Promasy.Modules.Auth.UnitTests;

public class UserContextTests
{
    private static readonly Claim[] Claims =
    [
        new(ClaimTypes.Name, "5"), new(ClaimTypes.GivenName, "First"), new(ClaimTypes.Surname, "Last"),
        new(ClaimTypes.Email, "a@b.c"), new(PromasyClaims.Organization, "Org"), new(PromasyClaims.OrganizationId, "6"),
        new(PromasyClaims.Department, "Dep"), new(PromasyClaims.DepartmentId, "7"),
        new(PromasyClaims.SubDepartment, "Sub"), new(PromasyClaims.SubDepartmentId, "8")
    ];

    private readonly DefaultHttpContext _http = new();

    private UserContext.UserContext Create(params Claim[] claims)
    {
        if (claims.Length > 0)
        {
            _http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        }

        return new UserContext.UserContext(new HttpContextAccessor { HttpContext = _http });
    }

    [Fact]
    public void Values_come_from_the_claims()
    {
        var user = Create(Claims);

        Assert.True(user.IsAuthenticated());
        Assert.Equal((5, 6, 7, 8), (user.GetId(), user.GetOrganizationId(), user.GetDepartmentId(), user.GetSubDepartmentId()));
        Assert.Equal(("First", "Last", "a@b.c"), (user.GetFirstName(), user.GetLastName(), user.GetEmail()));
        Assert.Equal(("Org", "Dep", "Sub"), (user.GetOrganization(), user.GetDepartment(), user.GetSubDepartment()));
    }

    [Fact]
    public void Anonymous_user_has_default_values()
    {
        var user = Create();

        Assert.False(user.IsAuthenticated());
        Assert.Equal((0, 0), (user.GetId(), user.GetOrganizationId()));
        Assert.Equal("", user.GetFirstName());
        Assert.Empty(user.GetRoles());
        Assert.False(user.HasRoles(1));
    }

    [Fact]
    public void There_can_be_no_request()
    {
        var user = new UserContext.UserContext(new HttpContextAccessor());
        var time = DateTime.UtcNow;

        Assert.False(user.IsAuthenticated());
        Assert.Null(user.GetIpAddress());
        Assert.Equal("en-US", user.GetLocalizationCulture());
        Assert.Equal(time, user.AsUserTime(time));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-006")]
    public void Missing_department_claims_are_handled_as_the_organization()
    {
        var user = Create(new Claim(ClaimTypes.Name, "5"));

        Assert.Equal((0, 0, 0), (user.GetOrganizationId(), user.GetDepartmentId(), user.GetSubDepartmentId()));
    }

    [Fact]
    public void Roles_are_compared_by_number()
    {
        var user = Create(new Claim(ClaimTypes.Role, "10"));

        Assert.Equal([RoleName.User], user.GetRoles());
        Assert.True(user.HasRoles(1, 10));
        Assert.False(user.HasRoles(1));
        Assert.False(user.HasRoles());
    }

    [Fact]
    public void Time_is_converted_to_the_zone_of_the_user()
    {
        _http.Request.Headers["Time-Zone"] = "Europe/Kyiv";
        var user = Create(Claims);

        Assert.Equal(new DateTime(2025, 1, 1, 14, 0, 0), user.AsUserTime(new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2025, 7, 1, 15, 0, 0), user.AsUserTime(new DateTime(2025, 7, 1, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-007")]
    public void Unknown_time_zone_is_ignored()
    {
        _http.Request.Headers["Time-Zone"] = "Mars/Olympus";
        var time = DateTime.UtcNow;

        Assert.Equal(time, Create(Claims).AsUserTime(time));
    }

    [Fact]
    public void Culture_and_address_come_from_the_request()
    {
        _http.Features.Set<IRequestCultureFeature>(new RequestCultureFeature(new RequestCulture("uk-UA"), null));
        _http.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.1");
        var user = Create(Claims);

        Assert.Equal("uk-UA", user.GetLocalizationCulture());
        Assert.Equal("10.0.0.1", user.GetIpAddress());
    }

    [Fact]
    public void Missing_claim_has_the_default_value()
    {
        Assert.Equal("x", ((ClaimsPrincipal?)null).GetClaimOrDefault("a", "x"));
        Assert.Equal("", new ClaimsPrincipal().GetClaimOrDefault("a"));
    }
}
