namespace Promasy.Core.Exceptions;

/// <summary>
/// A data operation was refused because of a business rule.
/// </summary>
public class RepositoryException : PromasyException
{
    public RepositoryException(string message) : base(message)
    {
    }
}