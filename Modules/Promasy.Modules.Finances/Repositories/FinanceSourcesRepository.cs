using Microsoft.EntityFrameworkCore;
using Promasy.Application.Helpers;
using Promasy.Application.Interfaces;
using Promasy.Application.Persistence;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Modules.Core.Pagination;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Finances.Dtos;
using Promasy.Modules.Finances.Interfaces;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.Repositories;

internal class FinanceSourcesRepository : IFinanceSourceRules, IFinanceSourcesRepository
{
    private readonly IDatabase _database;
    private readonly IUserContext _userContext;

    public FinanceSourcesRepository(IDatabase database, IUserContext userContext)
    {
        _database = database;
        _userContext = userContext;
    }
    
    public Task<bool> IsExistsAsync(int id, CancellationToken ct)
    {
        return _database.FinanceSources.AnyAsync(s => s.Id == id, ct);
    }

    public async Task<bool> IsNumberUniqueAsync(string number, int year, CancellationToken ct)
    {
        return await _database.FinanceSources
            .Where(s => s.Start.Year == year)
            .AnyAsync(s => EF.Functions.ILike(s.Number, LikePattern.Exact(number), LikePattern.EscapeCharacter), ct) == false;
    }

    public async Task<bool> IsNumberUniqueAsync(string number, int year, int id, CancellationToken ct)
    {
        return await _database.FinanceSources
            .Where(s => s.Start.Year == year && s.Id != id)
            .AnyAsync(s => EF.Functions.ILike(s.Number, LikePattern.Exact(number), LikePattern.EscapeCharacter), ct) == false;
    }

    public async Task<bool> CoversAssignedAmountAsync(int id, OrderType type, decimal total, CancellationToken ct)
    {
        var source = _database.FinanceSources.Where(s => s.Id == id);
        var isBelow = type switch
        {
            OrderType.Equipment => source.AnyAsync(s => total < s.TotalEquipment && total < s.FinanceDepartments
                .Where(d => d.Deleted == false) // todo: bug in EF Core
                .Sum(d => d.TotalEquipment), ct),
            OrderType.Material => source.AnyAsync(s => total < s.TotalMaterials && total < s.FinanceDepartments
                .Where(d => d.Deleted == false) // todo: bug in EF Core
                .Sum(d => d.TotalMaterials), ct),
            _ => source.AnyAsync(s => total < s.TotalServices && total < s.FinanceDepartments
                .Where(d => d.Deleted == false) // todo: bug in EF Core
                .Sum(d => d.TotalServices), ct)
        };

        return !await isBelow;
    }

    public Task<PagedResponse<FinanceSourceShortDto>> GetPagedListAsync(FinanceSourcesPagedRequest request)
    {
        return request.IncludeCalculatedAmounts
            ? GetPagedListExtendedAsync(request)
            : GetPagedListShortAsync(request);
    }

    private Task<PagedResponse<FinanceSourceShortDto>> GetPagedListShortAsync(FinanceSourcesPagedRequest request)
    {
        var query = _database.FinanceSources
            .AsNoTracking()
            .Where(f => f.Start.Year == request.Year);
        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => EF.Functions.ILike(u.Name, LikePattern.Contains(request.Search), LikePattern.EscapeCharacter) ||
                                     EF.Functions.ILike(u.Number, LikePattern.Contains(request.Search), LikePattern.EscapeCharacter));
        }

        return query
            .PaginateAsync(request,
                f => new FinanceSourceShortDto(f.Id, f.Number, f.Name, f.FundType, f.Start, f.End,
                    f.Kpkvk, f.TotalEquipment, f.TotalMaterials, f.TotalServices,
                    decimal.Zero, decimal.Zero, decimal.Zero, 
                    f.ModifierId ?? f.CreatorId,
                    PromasyDbFunction.GetEmployeeShortName(f.ModifierId ?? f.CreatorId),
                    f.ModifiedDate ?? f.CreatedDate));
    }

    private Task<PagedResponse<FinanceSourceShortDto>> GetPagedListExtendedAsync(FinanceSourcesPagedRequest request)
    {
        var query = _database.FinanceSourceWithSpendView
            .AsNoTracking()
            .Where(f => f.Start.Year == request.Year);
        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(u => EF.Functions.ILike(u.Name, LikePattern.Contains(request.Search), LikePattern.EscapeCharacter) ||
                                     EF.Functions.ILike(u.Number, LikePattern.Contains(request.Search), LikePattern.EscapeCharacter));
        }

        return query
            .PaginateAsync(request,
                f => new FinanceSourceShortDto(f.Id, f.Number, f.Name, f.FundType, f.Start, f.End,
                    f.Kpkvk, f.TotalEquipment, f.TotalMaterials, f.TotalServices,
                    f.LeftEquipment, f.LeftMaterials, f.LeftServices, 
                    f.ModifierId ?? f.CreatorId,
                    PromasyDbFunction.GetEmployeeShortName(f.ModifierId ?? f.CreatorId),
                    f.ModifiedDate ?? f.CreatedDate));
    }

    public Task<FinanceSourceDto?> GetByIdAsync(int id)
    {
        return _database.FinanceSourceWithSpendView
            .AsNoTracking()
            .Where(f => f.Id == id)
            .Select(f => new FinanceSourceDto(f.Id, f.Number, f.Name, f.FundType, f.Start, f.End,
                f.Kpkvk, f.TotalEquipment, f.TotalMaterials, f.TotalServices,
                f.UnassignedEquipment, f.UnassignedMaterials, f.UnassignedServices,
                f.LeftEquipment, f.LeftMaterials, f.LeftServices,
                f.ModifierId ?? f.CreatorId, PromasyDbFunction.GetEmployeeShortName(f.ModifierId ?? f.CreatorId),
                f.ModifiedDate ?? f.CreatedDate))
            .FirstOrDefaultAsync();
    }

    public async Task<int> CreateAsync(CreateFinanceSourceDto item)
    {
        var entity = new FinanceSource
        {
            Number = item.Number,
            Name = item.Name,
            Start = item.Start,
            End = item.End,
            Kpkvk = item.Kpkvk,
            FundType = item.FundType,
            TotalEquipment = item.TotalEquipment,
            TotalMaterials = item.TotalMaterials,
            TotalServices = item.TotalServices,
        };

        _database.FinanceSources.Add(entity);

        await _database.SaveChangesAsync();

        return entity.Id;
    }

    public async Task UpdateAsync(UpdateFinanceSourceDto item)
    {
        var entity = await _database.FinanceSources.FirstOrDefaultAsync(f => f.Id == item.Id);
        if (entity is null)
        {
            return;
        }
        
        entity.Number = item.Number;
        entity.Name = item.Name;
        entity.Start = item.Start;
        entity.End = item.End;
        entity.Kpkvk = item.Kpkvk;
        entity.FundType = item.FundType;
        entity.TotalEquipment = item.TotalEquipment;
        entity.TotalMaterials = item.TotalMaterials;
        entity.TotalServices = item.TotalServices;

        await _database.SaveChangesAsync();
    }

    public async Task DeleteByIdAsync(int id)
    {
        await using var trx = await _database.BeginTransactionAsync();
        try
        {
            var entity = await _database.FinanceSources.FirstOrDefaultAsync(f => f.Id == id);
            if (entity is null)
            {
                await trx.RollbackAsync();
                return;
            }

            // statuses go first: they are found through orders, which are filtered out once deleted
            await _database.OrderStatuses
                .Where(s => s.Order.FinanceSubDepartment.FinanceSourceId == entity.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Deleted, true)
                    .SetProperty(e => e.ModifiedDate, DateTime.UtcNow)
                    .SetProperty(e => e.ModifierId, _userContext.GetId()));

            await _database.Orders
                .Where(o => o.FinanceSubDepartment.FinanceSourceId == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Deleted, true)
                    .SetProperty(e => e.ModifiedDate, DateTime.UtcNow)
                    .SetProperty(e => e.ModifierId, _userContext.GetId()));
        
            await _database.FinanceSubDepartments
                .Where(f => f.FinanceSourceId == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Deleted, true)
                    .SetProperty(e => e.ModifiedDate, DateTime.UtcNow)
                    .SetProperty(e => e.ModifierId, _userContext.GetId()));
            
            _database.FinanceSources.Remove(entity);
            await _database.SaveChangesAsync();

            await trx.CommitAsync();
        }
        catch (Exception)
        {
            await trx.RollbackAsync();
            throw;
        }
    }

    public Task<bool> IsSameOrganizationAsync(int id, int userOrganizationId, CancellationToken ct)
    {
        return PermissionRulesRepositoryHelper.IsSameOrganizationAsync<FinanceSource>(_database, id, userOrganizationId, ct);
    }

    public Task<bool> IsSameDepartmentAsync(int id, int userDepartmentId, CancellationToken ct)
    {
        return _database.FinanceSources.AsNoTracking()
            .AnyAsync(fs => fs.Id == id && fs.FinanceDepartments.Any(fd => fd.SubDepartment.DepartmentId == userDepartmentId), ct);
    }

    public Task<bool> IsSameSubDepartmentAsync(int id, int userSubDepartmentId, CancellationToken ct)
    {
        return _database.FinanceSources.AsNoTracking()
            .AnyAsync(fs => fs.Id == id && fs.FinanceDepartments.Any(fd => fd.SubDepartmentId == userSubDepartmentId), ct);
    }

    public Task<bool> IsSameUserAsync(int id, int userId, CancellationToken ct)
    {
        return PermissionRulesRepositoryHelper.IsSameUserAsync<FinanceSource>(_database, id, userId, ct);
    }
}