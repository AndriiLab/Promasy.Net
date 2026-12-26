using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Promasy.Application.Persistence.Views;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Domain.Suppliers;
using Promasy.Domain.Vocabulary;

namespace Promasy.Application.Interfaces;

/// <summary>
/// Database of the application. Deleted entities are hidden, and a signed-in user sees only the own organization.
/// Audit fields, soft delete and the organization of new entities are handled on save.
/// </summary>
public interface IDatabase
{
    DbSet<Role> Roles { get; }
    DbSet<Employee> Employees { get; }
    /// <summary>
    /// Not limited to the organization of the signed-in user. Only for checks which concern all organizations.
    /// </summary>
    IQueryable<Employee> EmployeesOfAllOrganizations { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Address> Addresses { get; }
    DbSet<Unit> Units { get; }
    DbSet<OrderStatusHistory> OrderStatuses { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderGroup> OrderGroups { get; }
    DbSet<Cpv> Cpvs { get; }
    DbSet<Department> Departments { get; }
    DbSet<FinanceSubDepartment> FinanceSubDepartments { get; }
    DbSet<FinanceSource> FinanceSources { get; }
    DbSet<Organization> Organizations { get; }
    DbSet<Manufacturer> Manufacturers { get; }
    DbSet<ReasonForSupplierChoice> ReasonForSupplierChoice { get; }
    DbSet<SubDepartment> SubDepartments { get; }
    DbSet<Supplier> Suppliers { get; }

    DbSet<FinanceSubDepartmentsView> FinanceSubDepartmentsWithSpendView { get; }
    DbSet<FinanceSourceView> FinanceSourceWithSpendView { get; }

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = new());
    Task<int> SaveChangesAsync(CancellationToken ct = new());

    /// <summary>
    /// Waits until other transactions release the same lock. It is released at the end of the current transaction.
    /// </summary>
    Task AcquireLockAsync(DatabaseLock type, int id, CancellationToken ct = new());
}

/// <summary>
/// Kinds of locks, see <see cref="IDatabase.AcquireLockAsync"/>.
/// </summary>
public enum DatabaseLock
{
    RefreshTokens = 1
}

/// <summary>
/// Access to the entities by type, for generic code.
/// </summary>
public interface IExtendedDatabase : IDatabase
{
    DbSet<T> GetDbSet<T>() where T : class;
}