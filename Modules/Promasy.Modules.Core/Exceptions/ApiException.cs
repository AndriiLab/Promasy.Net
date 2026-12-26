using Microsoft.AspNetCore.Http;
using Promasy.Core.Exceptions;

namespace Promasy.Modules.Core.Exceptions;

/// <summary>
/// Stops the request with the given status, 422 by default. Without a message the response has no body.
/// </summary>
public class ApiException : PromasyException
{
    public int StatusCode { get; }
    public ApiException(string? message, int? statusCode = null) : base(message ?? string.Empty)
    {
        StatusCode = statusCode ?? StatusCodes.Status422UnprocessableEntity;
    }
}