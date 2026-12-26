using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Promasy.Application.Helpers;
using Promasy.Application.Interfaces;
using Promasy.Application.Persistence;
using Promasy.Core.Exceptions;
using Promasy.Core.Resources;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Pagination;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Orders.Dtos;
using Promasy.Modules.Orders.Interfaces;
using Promasy.Modules.Orders.Models;

namespace Promasy.Modules.Orders.Repositories;

internal class OrdersRepository : IOrderRules, IOrdersRepository
{
    private readonly IDatabase _database;
    private readonly IUserContext _userContext;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public OrdersRepository(IDatabase database, IUserContext userContext, IStringLocalizer<SharedResource> localizer)
    {
        _database = database;
        _userContext = userContext;
        _localizer = localizer;
    }
    
    public Task<bool> IsExistsAsync(int id, CancellationToken ct)
    {
        return _database.Orders.AnyAsync(o => o.Id == id, ct);
    }

    public Task<bool> IsCpvCanBeUsedAsync(int cpvId, CancellationToken ct)
    {
        return _database.Cpvs.AnyAsync(c => c.Id == cpvId && (c.IsTerminal || c.Level > 3), ct);
    }

    public Task<bool> IsFinanceSubDepartmentChangedAsync(int id, int financeSubDepartmentId, CancellationToken ct)
    {
        return _database.Orders.AnyAsync(o => o.Id == id && o.FinanceSubDepartmentId != financeSubDepartmentId, ct);
    }

    public Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, decimal total, OrderType type, CancellationToken ct)
    {
        return _database.FinanceSubDepartmentsWithSpendView
            .AnyAsync(s => s.Id == financeSubDepartmentId && 
                           (type == OrderType.Equipment
                            ? s.LeftEquipment
                            : type == OrderType.Material
                                ? s.LeftMaterials
                                : s.LeftServices) >= total,
                ct);
    }

    public async Task<bool> IsSufficientFundsAsync(int financeSubDepartmentId, int id, decimal total, OrderType type, CancellationToken ct)
    {
        // the old total is already reserved only when the order stays in the same budget and category
        var oldTotal = await _database.Orders
            .Where(o => o.Id == id && o.FinanceSubDepartmentId == financeSubDepartmentId && o.Type == type)
            .Select(o => (decimal?)o.Total)
            .FirstOrDefaultAsync(ct);
        if (total <= oldTotal)
        {
            return true;
        }

        var required = total - (oldTotal ?? 0);

        return await _database.FinanceSubDepartmentsWithSpendView
            .AnyAsync(s => s.Id == financeSubDepartmentId && 
                           (type == OrderType.Equipment
                               ? s.LeftEquipment
                               : type == OrderType.Material
                                   ? s.LeftMaterials
                                   : s.LeftServices) >= required,
                ct);
    }

    public async Task<OrderPagedResponse> GetPagedListAsync(OrdersPagedRequest request)
    {
        var query = _database.Orders
            .AsNoTracking()
            .Where(r => r.Type == request.Type);

        decimal? leftAmount = null;
        query = request.FinanceSourceId.HasValue 
            ? query.Where(o => o.FinanceSubDepartment.FinanceSourceId == request.FinanceSourceId)
            : query.Where(o => o.FinanceSubDepartment.FinanceSource.Start.Year == request.Year);

        // both filters are applied together: only DepartmentId is covered by the permission check
        var leftAmountQuery = _database.FinanceSubDepartmentsWithSpendView.AsNoTracking();
        if (request.DepartmentId.HasValue)
        {
            query = query.Where(o => o.FinanceSubDepartment.SubDepartment.DepartmentId == request.DepartmentId);
            leftAmountQuery = leftAmountQuery.Where(fs => fs.SubDepartment.DepartmentId == request.DepartmentId);
        }

        if (request.SubDepartmentId.HasValue)
        {
            query = query.Where(o => o.FinanceSubDepartment.SubDepartmentId == request.SubDepartmentId);
            leftAmountQuery = leftAmountQuery.Where(fs => fs.SubDepartmentId == request.SubDepartmentId);
        }

        if (request.FinanceSourceId.HasValue && (request.DepartmentId.HasValue || request.SubDepartmentId.HasValue))
        {
            leftAmount = await leftAmountQuery
                .Where(fs => fs.FinanceSourceId == request.FinanceSourceId)
                .SumAsync(fs =>
                    request.Type == OrderType.Material
                        ? fs.LeftMaterials
                        : request.Type == OrderType.Equipment
                            ? fs.LeftEquipment
                            : fs.LeftServices);
        }

        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => EF.Functions.ToTsVector("simple", u.Description)
                                         .Matches(EF.Functions.PlainToTsQuery("simple", request.Search))  ||
                                     EF.Functions.ILike(u.CatNum, LikePattern.Contains(request.Search), LikePattern.EscapeCharacter));
        }

        var spentAmount = await query.SumAsync(o => o.Total);
        var response = await query
            .PaginateAsync(request,
                o => new OrderShortDto(o.Id, o.Description, o.Total,
                    (int) o.Statuses.OrderByDescending(s => s.ModifiedDate ?? s.CreatedDate).Select(s => s.Status).FirstOrDefault(),
                    o.FinanceSubDepartment.FinanceSourceId, o.FinanceSubDepartment.SubDepartmentId,
                    o.FinanceSubDepartment.SubDepartment.DepartmentId,
                    o.ModifierId ?? o.CreatorId,
                    PromasyDbFunction.GetEmployeeShortName(o.ModifierId ?? o.CreatorId),
                    o.ModifiedDate ?? o.CreatedDate, o.CreatorId));

        return new OrderPagedResponse
        {
            Collection = response.Collection,
            Page = response.Page,
            Total = response.Total,
            SpentAmount = spentAmount,
            LeftAmount = leftAmount,
        };
    }

    public async Task<PagedResponse<OrderSuggestionDto>> GetOrderSuggestionsPagedListAsync(OrderSuggestionPagedRequest request)
    {
        var query = _database.Orders
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(o => o.Deleted == false);

        if (request.ExcludeId.HasValue)
        {
            query = query.Where(o => o.Id != request.ExcludeId);
        }
        
        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => EF.Functions.ToTsVector("simple", u.Description)
                                         .Matches(EF.Functions.PlainToTsQuery("simple", request.Search)));
        }

        if (!string.IsNullOrEmpty(request.CatNum))
        {
            query = query.Where(u => EF.Functions.ILike(u.CatNum, LikePattern.Contains(request.CatNum), LikePattern.EscapeCharacter));
        }
        
        var response = await query
            .PaginateAsync(request,
                o => new OrderSuggestionDto(o.Id, o.Description, o.CatNum,
                    o.OnePrice, o.Type, o.Kekv,
                    new OrderUnitDto(o.UnitId, o.Unit.Name),
                    new OrderCpvDto(o.CpvId, o.Cpv.Code, o.Cpv.DescriptionEnglish, o.Cpv.DescriptionUkrainian, o.Cpv.Level, o.Cpv.IsTerminal, o.Cpv.ParentId),
                    o.ManufacturerId.HasValue ? new OrderManufacturerDto(o.ManufacturerId.Value, o.Manufacturer.Name) : null,
                    o.SupplierId.HasValue ? new OrderSupplierDto(o.SupplierId.Value, o.Supplier.Name) : null,
                    o.ReasonId.HasValue ? new OrderReasonForSupplierChoiceShortDto(o.ReasonId.Value, o.Reason.Name) : null));

        return new PagedResponse<OrderSuggestionDto>
        {
            Collection = response.Collection,
            Page = response.Page,
            Total = response.Total,
        };
    }

    public Task<OrderDto?> GetByIdAsync(int id)
    {
        return _database.Orders
            .AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrderDto(o.Id, o.Description, o.CatNum,
                o.OnePrice, o.Amount, o.Total, o.Type, o.Kekv, o.ProcurementStartDate,
                new OrderUnitDto(o.UnitId, o.Unit.Name),
                new OrderCpvDto(o.CpvId, o.Cpv.Code, o.Cpv.DescriptionEnglish, o.Cpv.DescriptionUkrainian, o.Cpv.Level, o.Cpv.IsTerminal, o.Cpv.ParentId),
                new OrderFinanceSubDepartmentDto(o.FinanceSubDepartmentId, o.FinanceSubDepartment.FinanceSourceId, o.FinanceSubDepartment.FinanceSource.Name, o.FinanceSubDepartment.FinanceSource.Number),
                new OrderSubDepartmentDto(o.FinanceSubDepartment.SubDepartmentId, o.FinanceSubDepartment.SubDepartment.Name),
                new OrderDepartmentDto(o.FinanceSubDepartment.SubDepartment.DepartmentId, o.FinanceSubDepartment.SubDepartment.Department.Name),
                o.ManufacturerId.HasValue ? new OrderManufacturerDto(o.ManufacturerId.Value, o.Manufacturer.Name) : null,
                o.SupplierId.HasValue ? new OrderSupplierDto(o.SupplierId.Value, o.Supplier.Name) : null,
                o.ReasonId.HasValue ? new OrderReasonForSupplierChoiceShortDto(o.ReasonId.Value, o.Reason.Name) : null,
                o.ModifierId ?? o.CreatorId,
                PromasyDbFunction.GetEmployeeShortName(o.ModifierId ?? o.CreatorId),
                o.ModifiedDate ?? o.CreatedDate, o.CreatorId))
            .FirstOrDefaultAsync();
    }

    public Task<List<OrderDto>> GetByIdsAsync(IEnumerable<int> ids)
    {
        return _database.Orders
            .AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .Select(o => new OrderDto(o.Id, o.Description, o.CatNum,
                o.OnePrice, o.Amount, o.Total, o.Type, o.Kekv, o.ProcurementStartDate,
                new OrderUnitDto(o.UnitId, o.Unit.Name),
                new OrderCpvDto(o.CpvId, o.Cpv.Code, o.Cpv.DescriptionEnglish, o.Cpv.DescriptionUkrainian, o.Cpv.Level, o.Cpv.IsTerminal, o.Cpv.ParentId),
                new OrderFinanceSubDepartmentDto(o.FinanceSubDepartmentId, o.FinanceSubDepartment.FinanceSourceId, o.FinanceSubDepartment.FinanceSource.Name, o.FinanceSubDepartment.FinanceSource.Number),
                new OrderSubDepartmentDto(o.FinanceSubDepartment.SubDepartmentId, o.FinanceSubDepartment.SubDepartment.Name),
                new OrderDepartmentDto(o.FinanceSubDepartment.SubDepartment.DepartmentId, o.FinanceSubDepartment.SubDepartment.Department.Name),
                o.ManufacturerId.HasValue ? new OrderManufacturerDto(o.ManufacturerId.Value, o.Manufacturer.Name) : null,
                o.SupplierId.HasValue ? new OrderSupplierDto(o.SupplierId.Value, o.Supplier.Name) : null,
                o.ReasonId.HasValue ? new OrderReasonForSupplierChoiceShortDto(o.ReasonId.Value, o.Reason.Name) : null,
                o.ModifierId ?? o.CreatorId,
                PromasyDbFunction.GetEmployeeShortName(o.ModifierId ?? o.CreatorId),
                o.ModifiedDate ?? o.CreatedDate, o.CreatorId))
            .ToListAsync();
    }

    public async Task<int> CreateAsync(CreateOrderDto item)
    {
        await using var trx = await _database.BeginTransactionAsync();
        try
        {
            var entity = new Order
            {
                Description = item.Description,
                CatNum = item.CatNum,
                OnePrice = item.OnePrice,
                Amount = item.Amount,
                Type = item.Type,
                Kekv = item.Kekv,
                ProcurementStartDate = item.ProcurementStartDate,
                UnitId = item.UnitId,
                CpvId = item.CpvId,
                FinanceSubDepartmentId = item.FinanceSubDepartmentId,
                ManufacturerId = item.ManufacturerId,
                SupplierId = item.SupplierId,
                ReasonId = item.ReasonId,
                Statuses = new List<OrderStatusHistory>
                {
                    new() { Status = OrderStatus.Created }
                }
            };
            _database.Orders.Add(entity);
        
            await _database.SaveChangesAsync();

            if (!await IsSufficientFundsAsync(item.FinanceSubDepartmentId, 0, item.Type, CancellationToken.None))
            {
                throw new RepositoryException(_localizer["Insufficient funds for the order"]);
            }

            await trx.CommitAsync();
            
            return entity.Id;

        }
        catch (Exception)
        {
            await trx.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAsync(UpdateOrderDto item)
    {
        await using var trx = await _database.BeginTransactionAsync();
        try
        {
            var entity = await _database.Orders.FirstOrDefaultAsync(o => o.Id == item.Id);
            if (entity is null)
            {
                await trx.RollbackAsync();
                return;
            }

            var oldTotal = entity.Total;
            var isMoved = entity.FinanceSubDepartmentId != item.FinanceSubDepartmentId || entity.Type != item.Type;

            entity.Description = item.Description;
            entity.CatNum = item.CatNum;
            entity.OnePrice = item.OnePrice;
            entity.Amount = item.Amount;
            entity.Type = item.Type;
            entity.Kekv = item.Kekv;
            entity.ProcurementStartDate = item.ProcurementStartDate;
            entity.UnitId = item.UnitId;
            entity.CpvId = item.CpvId;
            entity.FinanceSubDepartmentId = item.FinanceSubDepartmentId;
            entity.ManufacturerId = item.ManufacturerId;
            entity.SupplierId = item.SupplierId;
            entity.ReasonId = item.ReasonId;
        
            await _database.SaveChangesAsync();

            // the same rule as in the validation: an order which has not grown is allowed in an exceeded budget
            if ((isMoved || entity.Total > oldTotal)
                && !await IsSufficientFundsAsync(item.FinanceSubDepartmentId, 0, item.Type, CancellationToken.None))
            {
                throw new RepositoryException(_localizer["Insufficient funds for the order"]);
            }

            await trx.CommitAsync();
        }
        catch (Exception)
        {
            await trx.RollbackAsync();
            throw;
        }
    }

    public async Task DeleteByIdAsync(int id)
    {
        var entity = await _database.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (entity is null)
        {
            return;
        }

        await _database.OrderStatuses
            .Where(s => s.OrderId == entity.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Deleted, true)
                .SetProperty(e => e.ModifiedDate, DateTime.UtcNow)
                .SetProperty(e => e.ModifierId, _userContext.GetId()));

        _database.Orders.Remove(entity);
        await _database.SaveChangesAsync();
    }

    public Task<bool> IsSameOrganizationAsync(int id, int userOrganizationId, CancellationToken ct)
    {       
        return PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Order>(_database, id, userOrganizationId, ct);
    }

    public Task<bool> IsSameDepartmentAsync(int id, int userDepartmentId, CancellationToken ct)
    {
        return _database.Orders.AsNoTracking()
            .AnyAsync(o => o.Id == id && o.FinanceSubDepartment.SubDepartment.DepartmentId == userDepartmentId, ct);
    }

    public Task<bool> IsSameSubDepartmentAsync(int id, int userSubDepartmentId, CancellationToken ct)
    {
        return _database.Orders.AsNoTracking()
            .AnyAsync(o => o.Id == id && o.FinanceSubDepartment.SubDepartmentId == userSubDepartmentId, ct);
    }

    public Task<bool> IsSameUserAsync(int id, int userId, CancellationToken ct)
    {
        return PermissionRulesRepositoryHelper.IsSameUserAsync<Order>(_database, id, userId, ct);
    }

    public Task<bool> IsSameOrganizationAsync(int[] ids, int userOrganizationId, CancellationToken ct)
    {
        return PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Order>(_database, ids, userOrganizationId, ct);
    }

    public Task<bool> IsSameDepartmentAsync(int[] ids, int userDepartmentId, CancellationToken ct)
    {
        return _database.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .AllAsync(o => o.FinanceSubDepartment.SubDepartment.DepartmentId == userDepartmentId, ct);
    }

    public Task<bool> IsSameSubDepartmentAsync(int[] ids, int userSubDepartmentId, CancellationToken ct)
    {
        return _database.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .AllAsync(o => o.FinanceSubDepartment.SubDepartmentId == userSubDepartmentId, ct);
    }

    public Task<bool> IsSameUserAsync(int[] ids, int userId, CancellationToken ct)
    {
        return PermissionRulesRepositoryHelper.IsSameUserAsync<Order>(_database, ids, userId, ct);
    }
}