using Promasy.Application.Interfaces;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Modules.Finances.Dtos;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.Interfaces;

public interface IFinanceSubDepartmentsRepository : IRepository
{
    /// <summary>
    /// Returns a page of the budgets of the source.
    /// </summary>
    Task<PagedResponse<FinanceSubDepartmentDto>> GetPagedListAsync(int financeSourceId, PagedRequest request);
    /// <summary>
    /// Returns a page of the budgets of the sub-department whose source starts or ends in the year of the request.
    /// </summary>
    Task<PagedResponse<FinanceSubDepartmentDto>> GetPagedListBySubDepartmentAsync(GetFinanceSubDepartmentsPagedRequest request);
    /// <summary>
    /// Returns the budget of the sub-department in the source, null when there is none.
    /// </summary>
    Task<FinanceSubDepartmentDto?> GetByFinanceSubDepartmentIdsAsync(int financeId, int subDepartmentId);
    /// <summary>
    /// Creates a budget and returns its id.
    /// </summary>
    Task<int> CreateAsync(CreateFinanceSubDepartmentDto item);
    /// <summary>
    /// Changes the budget. Does nothing when it does not exist.
    /// </summary>
    Task UpdateAsync(UpdateFinanceSubDepartmentDto item);
    /// <summary>
    /// Deletes the budget with its orders. Does nothing when it does not exist.
    /// </summary>
    Task DeleteByFinanceSubDepartmentIdsAsync(int financeId, int subDepartmentId);
}