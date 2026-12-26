using System.Security.Claims;
using Promasy.Application.Interfaces;
using Promasy.Modules.Auth.Dtos;
using Promasy.Modules.Core.Modules;

namespace Promasy.Modules.Auth.Interfaces;

internal interface IEmployeesRepository : IRepository
{
    /// <summary>
    /// Finds an employee by the user name in any case, null when there is none.
    /// </summary>
    Task<EmployeePasswordDto?> GetEmployeeDataByUserNameAsync(string userName);
    /// <summary>
    /// Returns the claims for the access token, null when there is no such employee.
    /// </summary>
    Task<Claim[]?> GetEmployeeClaimsByIdAsync(int id);
    /// <summary>
    /// Stores the new hash, removes the legacy salt and revokes the refresh tokens of the employee. Does nothing for an unknown employee.
    /// </summary>
    Task SetEmployeePasswordAsync(int id, string hash);
}