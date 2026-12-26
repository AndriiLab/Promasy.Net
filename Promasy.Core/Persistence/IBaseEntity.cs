using System;

namespace Promasy.Core.Persistence;

/// <summary>
/// Entity with an id and audit fields. The audit fields are set on save, do not set them by hand.
/// </summary>
public interface IBaseEntity
{
    int Id { get; set; }
    DateTime CreatedDate { get; set; }
    DateTime? ModifiedDate { get; set; }
    int CreatorId { get; set; }
    int? ModifierId { get; set; }
}