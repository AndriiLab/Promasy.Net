using System;

namespace Promasy.Core.Exceptions;

/// <summary>
/// Base of the exceptions whose message is safe to show to the user. The API returns the message in the response.
/// </summary>
public abstract class PromasyException : Exception
{
    protected PromasyException(string message) : base(message)
    {
    }
}