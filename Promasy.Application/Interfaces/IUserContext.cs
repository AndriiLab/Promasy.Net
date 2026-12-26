using Promasy.Domain.Employees;

namespace Promasy.Application.Interfaces;

/// <summary>
/// User of the current request. It is the only source of the user, the organization and the roles.
/// </summary>
public interface IUserContext
{
    /// <summary>
    /// Tells if there is a signed-in user. Other values are meaningful only then.
    /// </summary>
    bool IsAuthenticated();
    int GetId();
    string GetFirstName();
    string GetLastName();
    string GetEmail();
    string GetOrganization();
    int GetOrganizationId();
    string GetDepartment();
    int GetDepartmentId();
    string GetSubDepartment();
    int GetSubDepartmentId();
    /// <summary>
    /// Address of the client, <c>null</c> when it is unknown.
    /// </summary>
    string? GetIpAddress();
    /// <summary>
    /// Name of the culture of the request, one of <see cref="Promasy.Core.Constants.LocalizationCulture"/>.
    /// </summary>
    string GetLocalizationCulture();
    /// <summary>
    /// Converts the time to the time zone from the <c>Time-Zone</c> header. Without the header or with an unknown zone the time stays in UTC.
    /// </summary>
    DateTime AsUserTime(DateTime utcTime);
    /// <summary>
    /// Checks that the user has at least one of the roles.
    /// </summary>
    /// <param name="roles">numbers of <see cref="RoleName"/></param>
    bool HasRoles(params int[] roles);
    IReadOnlyCollection<RoleName> GetRoles();
}