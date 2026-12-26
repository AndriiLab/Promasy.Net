using EntityFrameworkCore.Triggered;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;
using Promasy.Persistence.Context;

namespace Promasy.Persistence.Triggers;

/// <summary>
/// Assigns new entities to the organization of the current user, unless the organization is set.
/// </summary>
public class OrganizationAssociatedTrigger : IBeforeSaveTrigger<IOrganizationAssociated>
{
    private readonly PromasyContext _context;
    private readonly IUserContext _userContext;

    public OrganizationAssociatedTrigger(PromasyContext context, IUserContext userContext)
    {
        _context = context;
        _userContext = userContext;
    }
    
    public void BeforeSave(ITriggerContext<IOrganizationAssociated> context)
    {
        if (context.ChangeType != ChangeType.Added)
            return;

        var entry = _context.Entry(context.Entity);
        if (entry.Entity.OrganizationId < 1)
        {
            entry.Entity.OrganizationId = _userContext.GetOrganizationId(); 
        }
    }
}