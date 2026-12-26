using System.Collections.Generic;
using Promasy.Core.Persistence;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;

namespace Promasy.Domain.Organizations;

public class SubDepartment : OrganizationEntity
{
    public string Name { get; set; }
        
    public int DepartmentId { get; set; }
    public virtual Department Department { get; set; }
        
    public virtual ICollection<Employee> Employees { get; set; }
    public virtual ICollection<FinanceSubDepartment> FinanceDepartments { get; set; }
}

/// <summary>
/// Name of the sub-department which is created together with a department.
/// </summary>
public static class SubDepartmentName
{
    public const string Default = "<відсутній>";
}