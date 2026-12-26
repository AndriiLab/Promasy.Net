namespace Promasy.Core.Persistence;

/// <summary>
/// Base of the entities which belong to an organization.
/// </summary>
public class OrganizationEntity : Entity, IOrganizationAssociated
{
    public int OrganizationId { get; set; }
}