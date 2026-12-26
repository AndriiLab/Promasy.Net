namespace Promasy.Application.Interfaces;

/// <summary>
/// Sign-in and passwords of employees.
/// </summary>
public interface IAuthService : IService
{
    /// <summary>
    /// Checks the credentials and signs the employee in for the current request.
    /// A password stored in the legacy format is hashed again with the current algorithm.
    /// </summary>
    /// <returns>id of the employee, <c>null</c> when the user name or the password is wrong</returns>
    Task<int?> AuthAsync(string userName, string password);
    /// <summary>
    /// Makes the employee the user of the current request. Does nothing when the employee does not exist.
    /// </summary>
    Task SetUserContextAsync(int id);
    /// <summary>
    /// Hashes and saves the password. Does nothing when the employee does not exist.
    /// </summary>
    Task SetEmployeePasswordAsync(int id, string password);
}