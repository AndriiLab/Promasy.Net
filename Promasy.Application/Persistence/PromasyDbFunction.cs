namespace Promasy.Application.Persistence;

/// <summary>
/// Functions of the database, only for use in queries.
/// </summary>
public static class PromasyDbFunction
{
    /// <summary>
    /// Last name with initials of the employee, also of a deleted one.
    /// </summary>
    public static string? GetEmployeeShortName(int employeeId)
        => throw new NotSupportedException("It is DB function");
}
