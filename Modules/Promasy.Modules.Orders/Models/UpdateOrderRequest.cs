using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;
using Promasy.Core.Resources;
using Promasy.Domain.Finances;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Validation;
using Promasy.Modules.Orders.Interfaces;

namespace Promasy.Modules.Orders.Models;

public record UpdateOrderRequest(int Id, string Description, string? CatNum, decimal OnePrice, decimal Amount,
    OrderType Type, string? Kekv, DateOnly? ProcurementStartDate, int UnitId, int CpvId,
    int FinanceSubDepartmentId, int? ManufacturerId, int? SupplierId, int? ReasonId) : IRequestWithPermissionValidation
{
    public int GetId() => Id;
}

internal class UpdateOrderRequestValidator : AbstractPermissionsValidator<UpdateOrderRequest>
{
    public UpdateOrderRequestValidator(IStringLocalizer<SharedResource> localizer, IRules<Unit> unitRules,
        IOrderRules rules, IRules<FinanceSubDepartment> financeSubDepartmentRules, IRules<Manufacturer> manufacturerRules,
        IRules<Supplier> supplierRules, IRules<ReasonForSupplierChoice> reasonForSupplierChoiceRules, IUserContext userContext)
        : base(rules, userContext, localizer)
    {
        RuleFor(r => r.Id)
            .MustAsync(rules.IsExistsAsync)
            .WithMessage(localizer["Order not exists"]);
        
        RuleFor(r => r.Description)
            .NotEmpty()
            .MinimumLength(3)
            .MaximumLength(PersistenceConstant.FieldLarge);
        
        RuleFor(r => r.CatNum)
            .MaximumLength(PersistenceConstant.FieldMedium);
        
        RuleFor(r => r.OnePrice)
            .GreaterThan(0);
        
        RuleFor(r => r.Amount)
            .GreaterThan(0);
        
        RuleFor(r => r.Type)
            .Must(t => Enum.GetValues<OrderType>().Any(e => e == t))
            .WithMessage(localizer["Order type not exists"]);
        
        RuleFor(r => r.Kekv)
            .MaximumLength(PersistenceConstant.FieldMini);
        
        RuleFor(r => r.UnitId)
            .MustAsync(unitRules.IsExistsAsync)
            .WithMessage(localizer["Unit not exists"]);
        
        RuleFor(r => r.CpvId)
            .MustAsync(rules.IsCpvCanBeUsedAsync)
            .WithMessage(localizer["CPV not exists or it cannot be used"]);
        
        RuleFor(r => r.FinanceSubDepartmentId)
            .MustAsync(financeSubDepartmentRules.IsExistsAsync)
            .WithMessage(localizer["Finance source not exists"]);

        // checked only on change, so orders created before moving to another sub-department stay editable
        RuleFor(r => r.FinanceSubDepartmentId)
            .MustAsync(async (r, financeSubDepartmentId, t) =>
                !await rules.IsFinanceSubDepartmentChangedAsync(r.Id, financeSubDepartmentId, t)
                || await CanUseFinanceSubDepartmentAsync(financeSubDepartmentId, financeSubDepartmentRules, userContext, t))
            .WithMessage(localizer["Action not permitted"])
            .WithErrorCode(StatusCodes.Status403Forbidden.ToString());

        When(r => !string.IsNullOrEmpty(r.CatNum), () =>
        {
            RuleFor(r => r.ManufacturerId)
                .NotEmpty()
                .GreaterThan(0)
                .WithMessage(localizer["Manufacturer not exists"]);
        });

        When(r => r.ManufacturerId.HasValue, () =>
        {
            RuleFor(r => r.ManufacturerId!.Value)
                .MustAsync(manufacturerRules.IsExistsAsync)
                .WithMessage(localizer["Manufacturer not exists"]);
        });
        
        When(r => r.ReasonId.HasValue, () =>
        {
            RuleFor(r => r.ReasonId!.Value)
                .MustAsync(reasonForSupplierChoiceRules.IsExistsAsync)
                .WithMessage(localizer["Reason for supplier choice not exists"]);
            
            RuleFor(r => r.SupplierId)
                .NotEmpty()
                .GreaterThan(0)
                .WithMessage(localizer["Supplier not exists"]);
        });
        
        When(r => r.SupplierId.HasValue, () =>
        {
            RuleFor(r => r.SupplierId!.Value)
                .MustAsync(supplierRules.IsExistsAsync)
                .WithMessage(localizer["Supplier not exists"]);
            
            RuleFor(r => r.ReasonId)
                .NotEmpty()
                .GreaterThan(0)
                .WithMessage(localizer["Reason for supplier choice not exists"]);
        });

        RuleFor(r => r)
            .MustAsync((r, t) => rules.IsSufficientFundsAsync(r.FinanceSubDepartmentId, r.Id, r.Amount * r.OnePrice, r.Type, t))
            .WithMessage(localizer["Insufficient funds for the order"]);
    }

    private static Task<bool> CanUseFinanceSubDepartmentAsync(int id, IRules<FinanceSubDepartment> rules,
        IUserContext userContext, CancellationToken ct)
    {
        return GetCondition(OrderRoleConditions.Create, userContext) switch
        {
            PermissionCondition.Allowed => Task.FromResult(true),
            PermissionCondition.SameDepartment => rules.IsSameDepartmentAsync(id, userContext.GetDepartmentId(), ct),
            PermissionCondition.SameSubDepartment => rules.IsSameSubDepartmentAsync(id, userContext.GetSubDepartmentId(), ct),
            _ => Task.FromResult(false)
        };
    }
}