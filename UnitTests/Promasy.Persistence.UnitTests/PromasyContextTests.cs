using Microsoft.EntityFrameworkCore;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;
using Promasy.Domain.Orders;
using Promasy.Persistence.Context;
using Promasy.Tests.Common.Database;

namespace Promasy.Persistence.UnitTests;

public class PromasyContextTests : IDisposable
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task User_sees_only_the_data_of_the_own_organization()
    {
        _db.Data.AddUnit("Own");
        _db.Data.AddUnit("Foreign", organizationId: 2);
        _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource("Own").Id);
        _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource("Foreign", organizationId: 2).Id, 4);
        var database = _db.Open();

        Assert.Equal(["Own"], await database.Units.Select(u => u.Name).ToListAsync(Ct));
        Assert.Equal([1], await database.Organizations.Select(o => o.Id).ToListAsync(Ct));
        Assert.Equal([1, 2], await database.Departments.Select(o => o.Id).Order().ToListAsync(Ct));
        Assert.Equal([1, 2, 3], await database.SubDepartments.Select(o => o.Id).Order().ToListAsync(Ct));
        Assert.Equal([1, 2, 3], await database.Employees.Select(o => o.Id).Order().ToListAsync(Ct));
        Assert.Equal(["Own"], await database.FinanceSources.Select(f => f.Number).ToListAsync(Ct));
        Assert.Equal(["Own"], await database.FinanceSourceWithSpendView.Select(f => f.Number).ToListAsync(Ct));
        Assert.Equal([1], await database.FinanceSubDepartments.Select(f => f.SubDepartmentId).ToListAsync(Ct));
        Assert.Equal([1], await database.FinanceSubDepartmentsWithSpendView.Select(f => f.SubDepartmentId).ToListAsync(Ct));
    }

    [Fact]
    public async Task Organization_filter_uses_the_organization_of_each_user()
    {
        _db.Data.AddUnit("First");
        _db.Data.AddUnit("Second", organizationId: 2);

        _db.User.OrganizationId = 2;

        Assert.Equal(["Second"], await _db.Open().Units.Select(u => u.Name).ToListAsync(Ct));
    }

    [Fact]
    public async Task Without_a_user_all_organizations_are_visible()
    {
        _db.User.Authenticated = false;

        Assert.Equal(2, await _db.Open().Organizations.CountAsync(Ct));
    }

    [Fact]
    public async Task A_required_reference_to_a_deleted_row_hides_the_referencing_row()
    {
        var source = _db.Data.AddFinanceSource();
        _db.Data.AddFinanceSubDepartment(source.Id);
        _db.Data.Use(c => c.FinanceSources.Single().Deleted = true);

        Assert.Empty(await _db.Open().FinanceSubDepartments.Select(f => f.Id).ToListAsync(Ct));
    }

    [Fact]
    public void Every_soft_deletable_entity_has_a_filter()
    {
        var types = _db.OpenContext().Model.GetEntityTypes()
            .Where(t => typeof(ISoftDeletable).IsAssignableFrom(t.ClrType)).ToList();

        Assert.NotEmpty(types);
        Assert.All(types, t => Assert.NotEmpty(t.GetDeclaredQueryFilters()));
    }

    [Fact]
    public async Task Order_total_is_zero_for_a_deleted_order()
    {
        var budget = _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource().Id);
        var id = _db.Data.AddOrder(budget.Id).Id;
        Assert.Equal(20, _db.Data.Find<Order>(id)!.Total);
        var database = _db.Open();

        database.Orders.Remove(await database.Orders.SingleAsync(Ct));
        await database.SaveChangesAsync(Ct);

        Assert.Equal(0, _db.Data.Find<Order>(id)!.Total);
    }

    [Fact]
    public async Task Lock_requires_a_transaction()
    {
        var database = _db.Open();

        await Assert.ThrowsAsync<InvalidOperationException>(() => database.AcquireLockAsync(DatabaseLock.RefreshTokens, 1, Ct));

        await using var transaction = await database.BeginTransactionAsync(Ct);
        await database.AcquireLockAsync(DatabaseLock.RefreshTokens, 1, Ct);
    }

    [Fact]
    public async Task Rolled_back_changes_are_not_saved()
    {
        var database = _db.Open();
        await using (var transaction = await database.BeginTransactionAsync(Ct))
        {
            database.Units.Add(new Unit { Name = "Box" });
            await database.SaveChangesAsync(Ct);
            await transaction.RollbackAsync(Ct);
        }

        Assert.Empty(await _db.Open().Units.ToListAsync(Ct));
    }

    [Fact]
    public void Database_exposes_the_sets_of_the_context()
    {
        var context = _db.OpenContext();
        var database = new PromasyDatabase(context);

        Assert.Same(context.Set<Unit>(), database.GetDbSet<Unit>());
        Assert.Same(context.Orders, database.Orders);
        Assert.Same(context.OrderGroups, database.OrderGroups);
        Assert.Same(context.OrderStatuses, database.OrderStatuses);
        Assert.Same(context.Addresses, database.Addresses);
        Assert.Same(context.Suppliers, database.Suppliers);
        Assert.Same(context.ReasonForSupplierChoice, database.ReasonForSupplierChoice);
        Assert.Same(context.Cpvs, database.Cpvs);
        Assert.Same(context.Roles, database.Roles);
        Assert.Same(context.RefreshTokens, database.RefreshTokens);
    }
}
