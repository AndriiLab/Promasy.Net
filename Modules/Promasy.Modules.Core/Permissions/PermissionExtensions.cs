using System.Security;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Core.Exceptions;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.OpenApi;
using Promasy.Modules.Core.Validation;

namespace Promasy.Modules.Core.Permissions;

public static class PermissionExtensions
{
    extension(RouteHandlerBuilder builder)
    {
        /// <summary>
        /// Allows the endpoint only for the roles and adds the permission to the permission matrix.
        /// </summary>
        /// <param name="app">application the endpoint is mapped to</param>
        /// <param name="tag">tag of the module</param>
        /// <param name="summary">description of the endpoint</param>
        /// <param name="action">permitted action, unique within the tag for each role</param>
        /// <param name="roleNames">permitted roles, all when empty</param>
        public RouteHandlerBuilder WithAuthorization(WebApplication app,
            string tag, string summary, PermissionAction action, params RoleName[] roleNames)
        {
            var permissionsService = app.Services.GetRequiredService<IPermissionsServiceBuilder>();
            var roles = roleNames.Length > 0 ? roleNames.Distinct().ToArray() : Enum.GetValues<RoleName>();
            foreach (var role in roles)
            {
                permissionsService.AddPermission(tag, action, role, PermissionCondition.Allowed);
            }

            builder.RequireAuthorization(p => UpdatePolicy(p, roles).Build());

            builder.WithApiDescription(tag, $"{tag}|{action}", summary);

            return builder;
        }

        /// <summary>
        /// Allows the endpoint for the roles under their conditions, validates the request and adds the permissions to the matrix.
        /// The model must be the first argument of the endpoint and its validator an <see cref="Validation.AbstractPermissionsValidator{TModel}"/>.
        /// </summary>
        /// <param name="app">application the endpoint is mapped to</param>
        /// <param name="tag">tag of the module</param>
        /// <param name="summary">description of the endpoint</param>
        /// <param name="action">permitted action, unique within the tag for each role</param>
        /// <param name="roleConditions">condition of each permitted role; when empty, every role is allowed</param>
        public RouteHandlerBuilder WithAuthorizationAndValidation<TModel>(WebApplication app, 
            string tag, string summary, PermissionAction action, params (RoleName Role, PermissionCondition Condition)[] roleConditions)
            where TModel : IRequestWithPermissionValidation
        {
            if (!app.Services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IValidator<TModel>)))
                throw new ServiceException($"Validator for {typeof(TModel).Name} is not registered ({tag}/{action})");

            var permissionsService = app.Services.GetRequiredService<IPermissionsServiceBuilder>();
            var list = roleConditions;
            if(list.Length < 1)
                list = Enum.GetValues<RoleName>().Select(r => (r, PermissionCondition.Allowed)).ToArray();
            
            foreach (var roleCondition in list.GroupBy(c => c.Role))
            {
                if (roleCondition.Count() > 1) 
                    throw new SecurityException($"More than one {nameof(PermissionCondition)} registered for {action}/{roleCondition.Key}: {string.Join(", ", roleCondition.Select(c => c.Item2))}");

                var rc = roleCondition.First();
                permissionsService.AddPermission(tag, action, rc.Role, rc.Condition);
            }

            builder.RequireAuthorization(p => UpdatePolicy(p, list.Select(rc => rc.Role).ToArray()).Build());
        
            builder.WithApiDescription(tag, $"{tag}|{action}", summary);

            builder.WithPermissionsValidator<TModel>(list);

            return builder;
        }
    }

    private static AuthorizationPolicyBuilder UpdatePolicy(AuthorizationPolicyBuilder apb,
        RoleName[] roles)
    {
        if (roles.Length > 0)
            apb = apb.RequireRole(roles.Select(rn => ((int)rn).ToString()));

        return apb;
    }
}