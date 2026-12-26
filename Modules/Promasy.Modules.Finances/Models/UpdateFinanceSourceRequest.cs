using FluentValidation;
using Microsoft.Extensions.Localization;
using Promasy.Core.Persistence;
using Promasy.Core.Resources;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Modules.Finances.Interfaces;
using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Validation;

namespace Promasy.Modules.Finances.Models;

public record UpdateFinanceSourceRequest(int Id, string Number, string Name, FinanceFundType FundType,
    DateOnly Start, DateOnly End, string Kpkvk,
    decimal TotalEquipment, decimal TotalMaterials, decimal TotalServices) : IRequestWithPermissionValidation
{
    public int GetId() => Id;
}
    
internal class UpdateFinanceSourceRequestValidator : AbstractPermissionsValidator<UpdateFinanceSourceRequest>
{
    public UpdateFinanceSourceRequestValidator(IFinanceSourceRules rules, IUserContext userContext, IStringLocalizer<SharedResource> localizer) : base(rules, userContext, localizer)
    {
        RuleFor(r => r.Id)
            .MustAsync(rules.IsExistsAsync)
            .WithMessage(localizer["Finance source not exists"]);

        RuleFor(r => r.Number)
            .NotEmpty()
            .MaximumLength(PersistenceConstant.FieldMini);
        
        RuleFor(r => r.Name)
            .NotEmpty()
            .MaximumLength(PersistenceConstant.FieldMedium);
        
        RuleFor(r => r.FundType)
            .IsInEnum();
        
        RuleFor(r => r.Kpkvk)
            .NotEmpty()
            .MaximumLength(10);

        RuleFor(r => r.TotalEquipment)
            .GreaterThanOrEqualTo(0)
            .MustAsync((r, total, t) => rules.CoversAssignedAmountAsync(r.Id, OrderType.Equipment, total, t))
            .WithMessage(localizer["Total cannot be less than the assigned amount"]);
        
        RuleFor(r => r.TotalMaterials)
            .GreaterThanOrEqualTo(0)
            .MustAsync((r, total, t) => rules.CoversAssignedAmountAsync(r.Id, OrderType.Material, total, t))
            .WithMessage(localizer["Total cannot be less than the assigned amount"]);
        
        RuleFor(r => r.TotalServices)
            .GreaterThanOrEqualTo(0)
            .MustAsync((r, total, t) => rules.CoversAssignedAmountAsync(r.Id, OrderType.Service, total, t))
            .WithMessage(localizer["Total cannot be less than the assigned amount"]);

        RuleFor(r => r)
            .Must(r => r.Start <= r.End)
            .WithName(nameof(CreateFinanceSourceRequest.Start))
            .WithMessage(localizer["Start date cannot be ahead End date"]);
        
        RuleFor(r => r)
            .MustAsync((r, t) => rules.IsNumberUniqueAsync(r.Number, r.Start.Year, r.Id, t))
            .WithName(nameof(CreateFinanceSourceRequest.Number))
            .WithMessage(localizer["Number already defined in this year"]);
    }
}