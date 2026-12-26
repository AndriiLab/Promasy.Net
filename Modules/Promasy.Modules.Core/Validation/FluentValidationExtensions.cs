using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;

namespace Promasy.Modules.Core.Validation;

/// <summary>
/// Validation of requests before the endpoint runs.
/// </summary>
public static class FluentValidationExtensions
{
    /// <summary>
    /// Error codes returned as the response status instead of a validation problem, in order of precedence
    /// </summary>
    private static readonly int[] ProblemStatusCodes = [StatusCodes.Status403Forbidden, StatusCodes.Status409Conflict];

    /// <summary>
    /// Validates the argument with the registered validator, errors are returned with the status 400.
    /// </summary>
    /// <param name="builder">endpoint</param>
    /// <param name="argumentIndex">position of the model in the arguments of the endpoint</param>
    public static RouteHandlerBuilder WithValidator<TModel>(this RouteHandlerBuilder builder, int argumentIndex = 0)
        where TModel : class
    {
        builder.AddEndpointFilter(async (context, next) =>
            {
                var validator = context.HttpContext.RequestServices.GetService<IValidator<TModel>>();
                ArgumentNullException.ThrowIfNull(validator);

                var model = context.GetArgument<TModel>(argumentIndex);
                ArgumentNullException.ThrowIfNull(model);

                var result = await validator.ValidateAsync(model);
                if (result.IsValid)
                {
                    return await next(context);
                }

                return TypedResults.ValidationProblem(result.ToDictionary());
            })
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest);

        return builder;
    }
    
    /// <summary>
    /// Checks the permission and validates the argument. A missing permission is returned as 403, a conflict as 409,
    /// other errors as 400.
    /// </summary>
    /// <param name="builder">endpoint</param>
    /// <param name="roleConditions">condition of each permitted role</param>
    /// <param name="argumentIndex">position of the model in the arguments of the endpoint</param>
    public static RouteHandlerBuilder WithPermissionsValidator<TModel>(this RouteHandlerBuilder builder,
        IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)> roleConditions, int argumentIndex = 0)
        where TModel : IRequestWithPermissionValidation
    {
        builder.AddEndpointFilter(async (context, next) =>
            {
                var validator = context.HttpContext.RequestServices.GetService<IValidator<TModel>>();
                ArgumentNullException.ThrowIfNull(validator);
                
                ((IPermissionsValidator<TModel>)validator).SetRoleConditions(roleConditions);

                var model = context.GetArgument<TModel>(argumentIndex);
                ArgumentNullException.ThrowIfNull(model);

                var result = await validator.ValidateAsync(model);
                if (result.IsValid)
                {
                    return await next(context);
                }

                foreach (var statusCode in ProblemStatusCodes)
                {
                    var failure = result.Errors.FirstOrDefault(e => e.ErrorCode == statusCode.ToString());
                    if (failure is not null)
                    {
                        return TypedResults.Problem(failure.ErrorMessage, statusCode: statusCode);
                    }
                }

                return TypedResults.ValidationProblem(result.ToDictionary());
            })
            .Produces<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        return builder;
    }
}