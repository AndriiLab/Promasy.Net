using System;

namespace Promasy.Core.Persistence;

/// <summary>
/// Base of the entities with audit fields and soft delete.
/// </summary>
public class Entity : IBaseEntity, ISoftDeletable
{
    public int Id { get; set; }
    public DateTime CreatedDate { get; set; }
    public int CreatorId { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public int? ModifierId { get; set; }
    public bool Deleted { get; set; }
}