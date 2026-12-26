using Promasy.Core.Persistence;
using Promasy.Domain.Finances;

namespace Promasy.Application.Persistence.Views;

/// <summary>
/// Finance source with the money not assigned to sub-departments (Unassigned*) and not spent by orders (Left*).
/// </summary>
public class FinanceSourceView : OrganizationEntity
{
    public string Number { get; set; }
    public string Name { get; set; }
    public FinanceFundType FundType { get; set; }
    public string Kpkvk { get; set; }

    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }

    public decimal TotalEquipment { get; set; }
    public decimal UnassignedEquipment { get; set; }
    public decimal LeftEquipment { get; set; }
    public decimal TotalMaterials { get; set; }
    public decimal UnassignedMaterials { get; set; }
    public decimal LeftMaterials { get; set; }
    public decimal TotalServices { get; set; }
    public decimal UnassignedServices { get; set; }
    public decimal LeftServices { get; set; }

}