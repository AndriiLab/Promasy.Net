namespace Promasy.Core.Persistence;

/// <summary>
/// Entity which is marked as deleted instead of being removed. Deleted entities are hidden from queries.
/// </summary>
public interface ISoftDeletable
{
    bool Deleted { get; set; }
}