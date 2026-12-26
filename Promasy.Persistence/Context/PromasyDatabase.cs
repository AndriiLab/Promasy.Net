using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Promasy.Application.Interfaces;
using Promasy.Application.Persistence.Views;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Domain.Suppliers;
using Promasy.Domain.Vocabulary;
using Z.EntityFramework.Plus;
using IDatabase = Promasy.Application.Interfaces.IDatabase;

namespace Promasy.Persistence.Context;

internal class PromasyDatabase : IExtendedDatabase
{
    private readonly PromasyContext _ctx;

    public PromasyDatabase(PromasyContext ctx)
    {
        _ctx = ctx;
    }

    public DbSet<Role> Roles => _ctx.Roles;
    public DbSet<Employee> Employees => _ctx.Employees;
    public IQueryable<Employee> EmployeesOfAllOrganizations => _ctx.Employees.AsNoFilter();
    public DbSet<RefreshToken> RefreshTokens => _ctx.RefreshTokens;
    public DbSet<Address> Addresses => _ctx.Addresses;
    public DbSet<Unit> Units => _ctx.Units;
    public DbSet<OrderStatusHistory> OrderStatuses => _ctx.OrderStatuses;
    public DbSet<Order> Orders => _ctx.Orders;
    public DbSet<OrderGroup> OrderGroups => _ctx.OrderGroups;
    public DbSet<Cpv> Cpvs => _ctx.Cpvs;
    public DbSet<Department> Departments => _ctx.Departments;
    public DbSet<FinanceSubDepartment> FinanceSubDepartments => _ctx.FinanceSubDepartments;
    public DbSet<FinanceSource> FinanceSources => _ctx.FinanceSources;
    public DbSet<Organization> Organizations => _ctx.Organizations;
    public DbSet<Manufacturer> Manufacturers => _ctx.Manufacturers;
    public DbSet<ReasonForSupplierChoice> ReasonForSupplierChoice => _ctx.ReasonForSupplierChoice;
    public DbSet<SubDepartment> SubDepartments => _ctx.SubDepartments;
    public DbSet<Supplier> Suppliers => _ctx.Suppliers;
    public DbSet<FinanceSubDepartmentsView> FinanceSubDepartmentsWithSpendView => _ctx.FinanceDepartmentsWithSpendView;
    public DbSet<FinanceSourceView> FinanceSourceWithSpendView => _ctx.FinanceSourceWithSpendView;

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken ct = new()) =>
        _ctx.Database.BeginTransactionAsync(ct);

    public Task<int> SaveChangesAsync(CancellationToken ct = new()) => _ctx.SaveChangesAsync(ct);

    public Task AcquireLockAsync(DatabaseLock type, int id, CancellationToken ct = new())
    {
        if (_ctx.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The lock requires a transaction");
        }

        return _ctx.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(int) type}, {id})", ct);
    }

    public DbSet<T> GetDbSet<T>() where T : class
        => _ctx.Set<T>();
}