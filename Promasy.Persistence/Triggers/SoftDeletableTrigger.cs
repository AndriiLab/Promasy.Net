using EntityFrameworkCore.Triggered;
using Microsoft.EntityFrameworkCore;
using Promasy.Core.Persistence;
using Promasy.Persistence.Context;

namespace Promasy.Persistence.Triggers;

/// <summary>
/// Marks removed entities as deleted instead of deleting the rows.
/// </summary>
public class SoftDeletableTrigger : IBeforeSaveTrigger<ISoftDeletable>
{
    private readonly PromasyContext _context;

    public SoftDeletableTrigger(PromasyContext context)
    {
        _context = context;
    }

    public void BeforeSave(ITriggerContext<ISoftDeletable> context)
    {
        if (context.ChangeType != ChangeType.Deleted)
            return;

        var entry = _context.Entry(context.Entity);
        context.Entity.Deleted = true;
        entry.State = EntityState.Modified;
    }
}