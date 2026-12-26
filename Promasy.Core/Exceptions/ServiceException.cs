namespace Promasy.Core.Exceptions;

/// <summary>
/// A service cannot do its work, for example because of missing data or wrong configuration.
/// </summary>
public class ServiceException : PromasyException
{
    public ServiceException(string message) : base(message)
    {
    }
}