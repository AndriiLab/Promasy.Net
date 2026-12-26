using System.Collections.Generic;
using Promasy.Core.Persistence;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;

namespace Promasy.Domain.Finances;

/// <summary>
/// Part of a finance source assigned to a sub-department. Orders are paid from it.
/// </summary>
public class FinanceSubDepartment : Entity
{
    public decimal TotalEquipment { get; set; }
    public decimal TotalMaterials { get; set; }
    public decimal TotalServices { get; set; }

    public int FinanceSourceId { get; set; }
    public FinanceSource FinanceSource { get; set; }
        
    public int SubDepartmentId { get; set; }
    public SubDepartment SubDepartment { get; set; }
        
    public virtual ICollection<Order> Orders { get; set; }
}