using System.Net;
using Microsoft.EntityFrameworkCore;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;

namespace Promasy.Modules.Finances.UnitTests;

public class FinanceSourcesTests : FinancesTestBase
{
    [Theory]
    [InlineData("?year=2025", "A-1,B-2")]
    [InlineData("?year=2025&extended=true", "A-1,B-2")]
    [InlineData("?year=2025&order=Number&desc=true", "B-2,A-1")]
    [InlineData("?year=2025&search=b-", "B-2")]
    [InlineData("?year=2025&extended=true&search=SOURCE%20B", "B-2")]
    [InlineData("?year=2024", "C-3")]
    [InlineData("?year=2023", "")]
    public async Task List_contains_the_sources_of_the_year(string query, string expected)
    {
        Db.Data.AddFinanceSource("A-1");
        Db.Data.AddFinanceSource("B-2");
        Db.Data.AddFinanceSource("C-3", year: 2024);
        Db.Data.AddFinanceSource("D-4", organizationId: 2, creatorId: 4);

        Assert.Equal(expected, string.Join(",", (await GetListAsync("/finances" + query)).Select(i => i.GetProperty("number").GetString())));
    }

    [Fact]
    public async Task Amounts_are_calculated()
    {
        var source = Db.Data.AddFinanceSource();
        var budget = Db.Data.AddFinanceSubDepartment(source.Id);
        Db.Data.AddOrder(budget.Id);
        Db.Data.AddOrder(budget.Id, o => (o.Type, o.Amount) = (OrderType.Equipment, 3));

        var item = await ReadAsync(await SendAsync(HttpMethod.Get, $"/finances/{source.Id}"));
        Assert.Equal((1000, 1000, 1000), Amounts(item, "total"));
        Assert.Equal((500, 500, 500), Amounts(item, "unassigned"));
        Assert.Equal((970, 980, 1000), Amounts(item, "left"));
        Assert.Equal((970, 980, 1000), Amounts((await GetListAsync("/finances?year=2025&extended=true")).Single(), "left"));
        Assert.Equal((0, 0, 0), Amounts((await GetListAsync("/finances?year=2025")).Single(), "left"));
    }

    [Fact]
    public async Task Missing_and_foreign_sources_are_not_found()
    {
        var foreign = Db.Data.AddFinanceSource(organizationId: 2, creatorId: 4).Id;

        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(HttpMethod.Get, "/finances/99"));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(HttpMethod.Get, $"/finances/{foreign}"));
    }

    [Fact]
    public async Task Source_is_created_and_updated()
    {
        var response = await SendAsync(HttpMethod.Post, "/finances", NewSource);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await ReadAsync(response)).GetProperty("id").GetInt32();
        AssertStored(NewSource);
        Assert.Equal(1, Db.Data.Find<FinanceSource>(id)!.OrganizationId);

        var changed = NewSource with
        {
            Number = "N-2", Name = "Other", FundType = Enum.GetValues<FinanceFundType>().Last(), Start = new DateOnly(2026, 2, 3),
            End = new DateOnly(2026, 4, 5), Kpkvk = "7", TotalEquipment = 1.25m, TotalMaterials = 2, TotalServices = 0
        };
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, $"/finances/{id}", ToUpdate(id, changed)));
        AssertStored(changed);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await GetStatusAsync(HttpMethod.Put, "/finances/99", ToUpdate(id, changed)));

        void AssertStored(Models.CreateFinanceSourceRequest e)
        {
            var s = Db.Data.Find<FinanceSource>(id)!;
            Assert.Equal(e, new Models.CreateFinanceSourceRequest(s.Number, s.Name, s.FundType, s.Start, s.End, s.Kpkvk,
                s.TotalEquipment, s.TotalMaterials, s.TotalServices));
        }
    }

    [Fact]
    public async Task Delete_also_deletes_the_budgets_and_orders()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var other = Db.Data.AddFinanceSource("FS-2").Id;
        var order = Db.Data.AddOrder(Db.Data.AddFinanceSubDepartment(source).Id).Id;
        var otherOrder = Db.Data.AddOrder(Db.Data.AddFinanceSubDepartment(other).Id).Id;

        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/finances/{source}"));
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/finances/{source}"));

        Assert.True(Db.Data.Find<FinanceSource>(source)!.Deleted);
        Assert.False(Db.Data.Find<FinanceSource>(other)!.Deleted);
        AssertOrder(order, true);
        AssertOrder(otherOrder, false);

        void AssertOrder(int id, bool isDeleted)
        {
            var stored = Db.Data.Find<Order>(id)!;
            Assert.Equal(isDeleted, stored.Deleted);
            Assert.Equal(isDeleted ? 1 : null, stored.ModifierId);
            Assert.Equal(isDeleted, Db.Data.Find<FinanceSubDepartment>(stored.FinanceSubDepartmentId)!.Deleted);
            Assert.All(Db.Data.Use(c => c.OrderStatuses.IgnoreQueryFilters().AsNoTracking().Where(s => s.OrderId == id).ToList()),
                s => Assert.Equal(isDeleted, s.Deleted));
        }
    }

    [Fact, Trait("Bug", "BUG-026")]
    public async Task Total_is_not_lowered_below_the_assigned_amount()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source);

        var response = await SendAsync(HttpMethod.Put, $"/finances/{source}",
            ToUpdate(source, NewSource with { TotalEquipment = 1000, TotalMaterials = 499, TotalServices = 1000 }));

        await AssertInvalidAsync(response, "TotalMaterials");
    }

    /// <summary>500 are assigned to sub-departments.</summary>
    [Theory, Trait("Bug", "BUG-026")]
    [InlineData(1000, 500, true)]
    [InlineData(1000, 499.99, false)]
    [InlineData(400, 400, true)]
    [InlineData(400, 450, true)]
    [InlineData(400, 399, false)]
    public async Task Total_can_be_kept_or_raised_when_too_much_is_assigned(decimal total, decimal newTotal, bool expected)
    {
        var source = Db.Data.AddFinanceSource(total: total).Id;
        Db.Data.AddFinanceSubDepartment(source);
        var deleted = Db.Data.AddFinanceSubDepartment(source, 2).Id;
        Db.Data.Use(c => c.FinanceSubDepartments.Remove(c.FinanceSubDepartments.Single(f => f.Id == deleted)));

        Assert.Equal(expected ? HttpStatusCode.Accepted : HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Put, $"/finances/{source}",
            ToUpdate(source, NewSource with { TotalEquipment = newTotal, TotalMaterials = newTotal, TotalServices = newTotal })));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-021")]
    public async Task Missing_source_cannot_be_updated()
    {
        Assert.NotEqual(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, "/finances/99", ToUpdate(99, NewSource)));
    }

    [Fact]
    public async Task Fund_types_are_listed()
    {
        Assert.Equal(Enum.GetValues<FinanceFundType>().Length, (await ReadAsync(await SendAsync(HttpMethod.Get, "/finances/all-fund-types"))).GetArrayLength());
    }
}
