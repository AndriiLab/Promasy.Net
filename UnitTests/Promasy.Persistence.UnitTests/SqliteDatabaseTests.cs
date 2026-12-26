using Microsoft.EntityFrameworkCore;
using Promasy.Application.Persistence;
using Promasy.Domain.Orders;
using Promasy.Tests.Common.Database;

namespace Promasy.Persistence.UnitTests;

/// <summary>
/// Checks the test database itself, the repository tests rely on it.
/// </summary>
public class SqliteDatabaseTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("piece", true)]
    [InlineData("%IEC%", true)]
    [InlineData("p_ece", true)]
    [InlineData("iec", false)]
    [InlineData("p\\_ece", false)]
    public async Task ILike_matches_as_in_PostgreSQL(string pattern, bool expected)
    {
        _db.Data.AddUnit();

        Assert.Equal(expected, await _db.Open().Units.AnyAsync(u => EF.Functions.ILike(u.Name, pattern), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("a_b", "a\\_b", null, false)]
    [InlineData("a\\xb", "a\\_b", null, true)]
    [InlineData("a_b", "a\\_b", "\\", true)]
    [InlineData("axb", "a\\_b", "\\", false)]
    [InlineData("a\\b", "a\\\\b", "\\", true)]
    [InlineData("a%b", "a!%b", "!", true)]
    [InlineData("axb", "a!%b", "!", false)]
    public async Task ILike_escapes_only_with_a_passed_character(string name, string pattern, string? escape, bool expected)
    {
        _db.Data.AddUnit(name);
        var units = _db.Open().Units.Where(u => u.Name == name);

        units = escape is null
            ? units.Where(u => EF.Functions.ILike(u.Name, pattern))
            : units.Where(u => EF.Functions.ILike(u.Name, pattern, escape));

        Assert.Equal(expected, await units.AnyAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Short_name_function_and_column_return_the_same_name()
    {
        var names = await _db.Open().Employees.Where(e => e.Id == 1)
            .Select(e => new { e.ShortName, Function = PromasyDbFunction.GetEmployeeShortName(e.Id) })
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Last1 F.M.", names.ShortName);
        Assert.Equal(names.ShortName, names.Function);
    }

    [Fact]
    public async Task Views_subtract_the_orders_of_each_type()
    {
        var source = _db.Data.AddFinanceSource();
        var budget = _db.Data.AddFinanceSubDepartment(source.Id);
        _db.Data.AddOrder(budget.Id);
        _db.Data.AddOrder(budget.Id, o => o.Type = OrderType.Equipment);
        _db.Data.AddOrder(budget.Id, o => o.Type = OrderType.Equipment);

        var budgetView = await _db.Open().FinanceSubDepartmentsWithSpendView.SingleAsync(TestContext.Current.CancellationToken);
        var sourceView = await _db.Open().FinanceSourceWithSpendView.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal((480, 460, 500), (budgetView.LeftMaterials, budgetView.LeftEquipment, budgetView.LeftServices));
        Assert.Equal((980, 960, 1000), (sourceView.LeftMaterials, sourceView.LeftEquipment, sourceView.LeftServices));
        Assert.Equal(500, sourceView.UnassignedMaterials);
    }

    [Fact]
    public async Task Decimal_sums_work()
    {
        var budget = _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource().Id);
        _db.Data.AddOrder(budget.Id, o => o.OnePrice = 0.1m);
        _db.Data.AddOrder(budget.Id, o => o.OnePrice = 0.2m);

        Assert.Equal(0.6m, await _db.Open().Orders.SumAsync(o => o.Total, TestContext.Current.CancellationToken));
    }
}
