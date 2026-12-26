using System;
using EntityFrameworkCore.Triggered;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;
using Promasy.Persistence.Context;

namespace Promasy.Persistence.Triggers;

/// <summary>
/// Sets the author and the date of a change. Without a signed-in user the given author is kept.
/// </summary>
public class EntityTrigger : IBeforeSaveTrigger<IBaseEntity>
{
    private readonly PromasyContext _context;
    private readonly IUserContext _userContext;

    public EntityTrigger(PromasyContext context, IUserContext userContext)
    {
        _context = context;
        _userContext = userContext;
    }
    
    public void BeforeSave(ITriggerContext<IBaseEntity> context)
    {
        var entry = _context.Entry(context.Entity);
        // nobody is signed in during seeding or logout with an expired token
        var userId = _userContext.IsAuthenticated() ? _userContext.GetId() : (int?)null;
        switch (context.ChangeType)
        {
            case ChangeType.Added:
                entry.Entity.CreatedDate = DateTime.UtcNow;
                entry.Entity.CreatorId = userId ?? entry.Entity.CreatorId;
                break;
            case ChangeType.Modified:
            case ChangeType.Deleted:
                entry.Entity.ModifiedDate = DateTime.UtcNow;
                entry.Entity.ModifierId = userId ?? entry.Entity.ModifierId;
                break;
            default:
                break;
        }
    }
}