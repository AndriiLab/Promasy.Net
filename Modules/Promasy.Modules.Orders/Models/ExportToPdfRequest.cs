using FluentValidation;
using Microsoft.Extensions.Localization;
using Promasy.Application.Interfaces;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Validation;
using Promasy.Modules.Orders.Interfaces;

namespace Promasy.Modules.Orders.Models;

public record ExportToPdfRequest(int[] OrderIds, Dictionary<RoleName, int> SignEmployees) : IRequestWithMultiplePermissionValidation
{
    public int GetId() => throw new NotSupportedException();
    public int[] GetIds() => OrderIds ?? [];
}

internal class ExportToPdfRequestValidator : AbstractPermissionsValidator<ExportToPdfRequest>
{
    public ExportToPdfRequestValidator(IOrderRules orderRules, IEmployeeRules employeeRules, 
        IStringLocalizer<SharedResource> localizer, IStringLocalizer<RoleName> roleLocalizer, IUserContext userContext) 
        : base(orderRules, userContext, localizer)
    {
        // bulk permission rules are satisfied by an empty list
        RuleFor(r => r.OrderIds)
            .NotEmpty();

        RuleForEach(r => r.OrderIds)
            .MustAsync(orderRules.IsExistsAsync)
            .WithMessage((_, id) => string.Format(localizer["Order {0} not exist"], id));
        
        RuleFor(r => r.SignEmployees)
            .Must(s => s is not null && (s.ContainsKey(RoleName.Director) || s.ContainsKey(RoleName.DeputyDirector)))
            .WithMessage(localizer["Director or deputy director must sign the orders"]);

        RuleForEach(r => r.SignEmployees)
            .MustAsync((kv, ct) => employeeRules.IsExistsWithRoleAsync(kv.Value, kv.Key, ct))
            .WithMessage((_, kv) => string.Format(localizer["Employee {0} not exist or not have role {1}"], kv.Value, roleLocalizer[kv.Key.ToString()]));
    }
}