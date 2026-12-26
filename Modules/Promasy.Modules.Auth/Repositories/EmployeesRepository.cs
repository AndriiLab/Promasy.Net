using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Modules.Auth.Dtos;
using Promasy.Modules.Auth.Helpers;
using Promasy.Modules.Auth.Interfaces;
using Promasy.Modules.Auth.UserContext;

namespace Promasy.Modules.Auth.Repositories;

internal class EmployeesRepository : IEmployeesRepository
{
    private readonly IDatabase _database;
    private readonly IUserContext _userContext;

    public EmployeesRepository(IDatabase database, IUserContext userContext)
    {
        _database = database;
        _userContext = userContext;
    }

    public Task<EmployeePasswordDto?> GetEmployeeDataByUserNameAsync(string userName)
    {
        return _database.Employees
            .AsNoTracking()
            .Where(e => e.UserName == userName.ToLower())
            .Select(e => new EmployeePasswordDto(e.Id, e.Password, e.Salt))
            .FirstOrDefaultAsync();
    }

    public async Task<Claim[]?> GetEmployeeClaimsByIdAsync(int id)
    {
        var employee = await _database.Employees
            .AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new {
                e.Id, 
                e.FirstName, 
                e.MiddleName, 
                e.LastName, 
                e.Email,
                Organization = e.SubDepartment.Department.Organization.Name,
                e.SubDepartment.Department.OrganizationId,
                Department =e.SubDepartment.Department.Name,
                e.SubDepartment.DepartmentId,
                SubDepartment = e.SubDepartment.Name,
                e.SubDepartmentId,
                Roles = e.Roles.Select(r => (int)r.Name).ToArray()
            })
            .FirstOrDefaultAsync();

        if (employee is null)
        {
            return null;
        }

        return
        [
            new Claim(ClaimTypes.Name, employee.Id.ToString()),
            new Claim(ClaimTypes.GivenName, employee.FirstName),
            new Claim(PromasyClaims.MiddleName, employee.MiddleName ?? string.Empty),
            new Claim(ClaimTypes.Surname, employee.LastName),
            new Claim(ClaimTypes.Email, employee.Email),
            new Claim(PromasyClaims.Organization, employee.Organization),
            new Claim(PromasyClaims.OrganizationId, employee.OrganizationId.ToString()),
            new Claim(PromasyClaims.Department, employee.Department),
            new Claim(PromasyClaims.DepartmentId, employee.DepartmentId.ToString()),
            new Claim(PromasyClaims.SubDepartment, employee.SubDepartment),
            new Claim(PromasyClaims.SubDepartmentId, employee.SubDepartmentId.ToString()),
            // one claim per role, IsInRole compares the whole value
            .. employee.Roles.Select(r => new Claim(ClaimTypes.Role, r.ToString())),
        ];
    }
    
    public async Task SetEmployeePasswordAsync(int id, string hash)
    {
        await using var trx = await _database.BeginTransactionAsync();
        // without it a token issued by a parallel login or refresh is not visible here and stays active
        await _database.AcquireLockAsync(DatabaseLock.RefreshTokens, id);

        var user = await _database.Employees.FirstOrDefaultAsync(e => e.Id == id);
        if (user is null)
        {
            return;
        }

        user.Password = hash;
        user.Salt = null;
        await _database.SaveChangesAsync();

        var now = DateTime.UtcNow;
        var ipAddress = _userContext.GetIpAddress();
        var userId = _userContext.IsAuthenticated() ? _userContext.GetId() : (int?)null;
        await _database.RefreshTokens
            .Where(rt => rt.EmployeeId == id && rt.Revoked == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(rt => rt.Revoked, now)
                .SetProperty(rt => rt.ReasonRevoked, TokenRevokeReason.Revoked)
                .SetProperty(rt => rt.RevokedByIp, ipAddress)
                .SetProperty(rt => rt.ModifiedDate, now)
                .SetProperty(rt => rt.ModifierId, rt => userId ?? rt.ModifierId));
        await trx.CommitAsync();
    }
}