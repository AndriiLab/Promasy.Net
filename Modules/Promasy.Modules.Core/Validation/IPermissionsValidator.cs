using System.Net;
using FluentValidation;
using Microsoft.Extensions.Localization;
using Promasy.Application.Interfaces;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;

namespace Promasy.Modules.Core.Validation;

/// <summary>
/// Validator which also checks the permission of the current user.
/// </summary>
public interface IPermissionsValidator<TModel> : IValidator<TModel> where TModel : IRequestWithPermissionValidation
{
    /// <summary>
    /// Sets the conditions of the endpoint. It must be called before the validation.
    /// </summary>
    void SetRoleConditions(IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)> rc);
}

/// <summary>
/// Base of the validators for endpoints with permission conditions. A missing permission is an error with the code 403.
/// Override a <c>Verify*</c> method when a condition needs more than the id of the request.
/// </summary>
public abstract class AbstractPermissionsValidator<TModel> : AbstractValidator<TModel>, IPermissionsValidator<TModel>
    where TModel : IRequestWithPermissionValidation
{
    private IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)>? _roleConditions;

    protected AbstractPermissionsValidator(IPermissionRules rules, IUserContext userContext,
        IStringLocalizer<SharedResource> localizer)
    {
        RuleFor(x => x)
            .MustAsync((x, t) => HasPermissionsAsync(x, rules, _roleConditions, userContext, localizer, t))
            .WithMessage(localizer["Action not permitted"])
            .WithErrorCode(((int)HttpStatusCode.Forbidden).ToString());
    }

    private Task<bool> HasPermissionsAsync(TModel model, IPermissionRules rules,
        IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)>? roleConditions, IUserContext userContext,
        IStringLocalizer<SharedResource> localizer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roleConditions);

        var condition = GetCondition(roleConditions, userContext);
        switch (condition)
        {
            case PermissionCondition.Forbidden:
                return Task.FromResult(false);
            case PermissionCondition.Allowed:
                return Task.FromResult(true);
            case PermissionCondition.SameOrganization:
                return VerifySameOrganizationAsync(model, rules, userContext, cancellationToken);
            case PermissionCondition.SameDepartment:
                return VerifySameDepartmentAsync(model, rules, userContext, cancellationToken);
            case PermissionCondition.SameSubDepartment:
                return VerifySameSubDepartmentAsync(model, rules, userContext, cancellationToken);
            case PermissionCondition.SameUser:
                return VerifySameUserAsync(model, rules, userContext, cancellationToken);
            default:
                throw new ArgumentOutOfRangeException(nameof(condition), condition,
                    localizer["Permission condition is not supported"]);
        }
    }

    /// <summary>
    /// Returns the condition of the most privileged role of the current user,
    /// or <see cref="PermissionCondition.Forbidden"/> when none of the user's roles is listed.
    /// </summary>
    protected static PermissionCondition GetCondition(
        IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)> roleConditions, IUserContext userContext)
    {
        return roleConditions
            .OrderBy(rc => (int)rc.Role)
            .Where(rc => userContext.HasRoles((int)rc.Role))
            .Select(rc => rc.Condition)
            .FirstOrDefault(PermissionCondition.Forbidden);
    }

    public void SetRoleConditions(IReadOnlyCollection<(RoleName Role, PermissionCondition Condition)> rc) =>
        _roleConditions = rc;

    protected virtual Task<bool> VerifySameOrganizationAsync(TModel model, IPermissionRules rules,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        if (model is IRequestWithMultiplePermissionValidation m && rules is IPermissionRulesWithMultipleItems rm)
        {
            return rm.IsSameOrganizationAsync(m.GetIds(), userContext.GetOrganizationId(), cancellationToken);
        }
        return rules.IsSameOrganizationAsync(model.GetId(), userContext.GetOrganizationId(), cancellationToken);
    }

    protected virtual Task<bool> VerifySameDepartmentAsync(TModel model, IPermissionRules rules,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        if (model is IRequestWithMultiplePermissionValidation m && rules is IPermissionRulesWithMultipleItems rm)
        {
            return rm.IsSameDepartmentAsync(m.GetIds(), userContext.GetDepartmentId(), cancellationToken);
        }
        return rules.IsSameDepartmentAsync(model.GetId(), userContext.GetDepartmentId(), cancellationToken);
    }

    protected virtual Task<bool> VerifySameSubDepartmentAsync(TModel model, IPermissionRules rules,
        IUserContext userContext, CancellationToken cancellationToken)
    {
        if (model is IRequestWithMultiplePermissionValidation m && rules is IPermissionRulesWithMultipleItems rm)
        {
            return rm.IsSameSubDepartmentAsync(m.GetIds(), userContext.GetSubDepartmentId(), cancellationToken);
        }
        return rules.IsSameSubDepartmentAsync(model.GetId(), userContext.GetSubDepartmentId(), cancellationToken);
    }

    protected virtual Task<bool> VerifySameUserAsync(TModel model, IPermissionRules rules, IUserContext userContext,
        CancellationToken cancellationToken)
    {
        if (model is IRequestWithMultiplePermissionValidation m && rules is IPermissionRulesWithMultipleItems rm)
        {
            return rm.IsSameUserAsync(m.GetIds(), userContext.GetId(), cancellationToken);
        }
        return rules.IsSameUserAsync(model.GetId(), userContext.GetId(), cancellationToken);
    }
}