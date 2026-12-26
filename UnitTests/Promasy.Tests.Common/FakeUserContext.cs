using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;

namespace Promasy.Tests.Common;

/// <summary>
/// User of the test. All values can be changed at any time, <see cref="Hosting.ModuleTestHost"/> signs in the same user.
/// </summary>
public class FakeUserContext : IUserContext
{
    public bool Authenticated { get; set; } = true;
    public int Id { get; set; } = 1;
    public int OrganizationId { get; set; } = 1;
    public int DepartmentId { get; set; } = 1;
    public int SubDepartmentId { get; set; } = 1;
    public RoleName[] Roles { get; set; } = [RoleName.Administrator];
    public string Culture { get; set; } = "en-US";
    public string? IpAddress { get; set; } = "127.0.0.1";

    public bool IsAuthenticated() => Authenticated;
    public int GetId() => Id;
    public string GetFirstName() => "First";
    public string GetLastName() => "Last";
    public string GetEmail() => "user@example.com";
    public string GetOrganization() => "Organization";
    public int GetOrganizationId() => OrganizationId;
    public string GetDepartment() => "Department";
    public int GetDepartmentId() => DepartmentId;
    public string GetSubDepartment() => "Sub-department";
    public int GetSubDepartmentId() => SubDepartmentId;
    public string? GetIpAddress() => IpAddress;
    public string GetLocalizationCulture() => Culture;
    public DateTime AsUserTime(DateTime utcTime) => utcTime;
    public bool HasRoles(params int[] roles) => Roles.Any(r => roles.Contains((int)r));
    public IReadOnlyCollection<RoleName> GetRoles() => Roles;
}
