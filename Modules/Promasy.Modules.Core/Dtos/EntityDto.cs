namespace Promasy.Modules.Core.Dtos;

/// <summary>
/// Entity with its last editor. The editor is the creator while nobody has changed the entity.
/// </summary>
public abstract record EntityDto(int Id, int EditorId, string Editor, DateTime EditedDate);