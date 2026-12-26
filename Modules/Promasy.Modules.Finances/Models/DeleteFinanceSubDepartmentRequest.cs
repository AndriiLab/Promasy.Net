using Microsoft.Extensions.Localization;
using Promasy.Application.Interfaces;
using Promasy.Core.Resources;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Validation;
using Promasy.Modules.Finances.Interfaces;

namespace Promasy.Modules.Finances.Models;

public record DeleteFinanceSubDepartmentRequest(int FinanceId, int SubDepartmentId) : IRequestWithPermissionValidation
{
    public int GetId() => throw new NotSupportedException();
}

internal class DeleteFinanceSubDepartmentRequestValidator : AbstractPermissionsValidator<DeleteFinanceSubDepartmentRequest>
{
    public DeleteFinanceSubDepartmentRequestValidator(IFinanceSubDepartmentRules rules, IUserContext userContext, IStringLocalizer<SharedResource> localizer)
        : base(rules, userContext, localizer)
    {
    }
}
