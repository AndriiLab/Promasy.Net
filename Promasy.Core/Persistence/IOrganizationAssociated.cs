namespace Promasy.Core.Persistence;

/// <summary>
/// Entity which belongs to an organization. Signed-in users see only the entities of their organization.
/// On insert the organization of the current user is used when it is not set.
/// </summary>
public interface IOrganizationAssociated
{
    int OrganizationId { get; set; }
}