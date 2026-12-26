namespace Promasy.Modules.Core.Responses;

/// <summary>
/// Page of a list. <c>Total</c> is the number of items on all pages.
/// </summary>
public class PagedResponse<TElement>
{
    public int Page { get; set; }
    public int Total { get; set; }
    public ICollection<TElement> Collection { get; set; } = new List<TElement>();
}