using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Promasy.Modules.Core.OpenApi;

public static class OpenApiExtensions
{
    /// <summary>
    /// Describes the endpoint in the API documentation.
    /// </summary>
    /// <param name="builder">endpoint</param>
    /// <param name="tag">group of the endpoint</param>
    /// <param name="id">name of the endpoint, unique in the application</param>
    /// <param name="summary">short description</param>
    /// <param name="description">optional details</param>
    public static RouteHandlerBuilder WithApiDescription(this RouteHandlerBuilder builder, string tag, string id,
        string summary, string? description = null)
    {
        builder.WithName(id)
            .WithSummary(summary ?? id)
            .WithTags(tag);

        if (description is not null)
        {
            builder.WithDescription(description);
        }

        return builder;
    }
}