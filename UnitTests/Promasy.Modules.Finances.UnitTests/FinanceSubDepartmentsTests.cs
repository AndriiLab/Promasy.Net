using System.Net;
using Promasy.Domain.Finances;
using Promasy.Domain.Orders;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.UnitTests;

public class FinanceSubDepartmentsTests : FinancesTestBase
{
    [Fact]
    public async Task List_contains_the_budgets_of_the_source()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddOrder(Db.Data.AddFinanceSubDepartment(source).Id);
        Db.Data.AddFinanceSubDepartment(source, 3, 100);
        Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("FS-2").Id, 2);

        var items = await GetListAsync($"/finances/{source}/sub-departments");

        Assert.Equal([1, 3], items.Select(i => i.GetProperty("subDepartmentId").GetInt32()));
        Assert.Equal(["Department 1", "Department 2"], items.Select(i => i.GetProperty("department").GetString()));
        Assert.Equal((500, 500, 500), Amounts(items[0], "total"));
        Assert.Equal((500, 480, 500), Amounts(items[0], "left"));
        Assert.Equal((100, 100, 100), Amounts(items[1], "left"));
    }

    [Fact, Trait("Bug", "BUG-027")]
    public async Task List_can_be_searched()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source);
        Db.Data.AddFinanceSubDepartment(source, 3);

        Assert.Single(await GetListAsync($"/finances/{source}/sub-departments?search=department%203"));
        Assert.Equal(3, (await GetListAsync($"/finances/{source}/sub-departments?search=DEPARTMENT%202")).Single()
            .GetProperty("subDepartmentId").GetInt32());
        Assert.Empty(await GetListAsync($"/finances/{source}/sub-departments?search=nothing"));
    }

    [Fact, Trait("Bug", "BUG-028")]
    public async Task List_can_be_ordered_by_department()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source);
        Db.Data.AddFinanceSubDepartment(source, 3);

        Assert.Equal(["Department 1", "Department 2"], (await GetListAsync($"/finances/{source}/sub-departments?order=Department"))
            .Select(i => i.GetProperty("department").GetString()));
    }

    [Fact, Trait("Bug", "BUG-028")]
    public async Task List_is_ordered_by_the_name_of_the_sub_department()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.Use(c => c.SubDepartments.Single(d => d.Id == 1).Name = "Z");
        Db.Data.AddFinanceSubDepartment(source);
        Db.Data.AddFinanceSubDepartment(source, 3);

        Assert.Equal(["Sub-department 3", "Z"], (await GetListAsync($"/finances/{source}/sub-departments?order=SubDepartment"))
            .Select(i => i.GetProperty("subDepartment").GetString()));
    }

    [Fact]
    public async Task List_by_sub_department_contains_the_sources_of_the_year()
    {
        Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("A-1").Id);
        Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("B-2", year: 2024).Id);
        var twoYears = Db.Data.AddFinanceSource("C-3", year: 2024).Id;
        Db.Data.Use(c => c.FinanceSources.Single(s => s.Id == twoYears).End = new DateOnly(2025, 6, 30));
        Db.Data.AddFinanceSubDepartment(twoYears);
        Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("D-4").Id, 2);

        var items = await GetListAsync("/departments/1/sub-departments/1/finances?year=2025");

        Assert.Equal(["A-1", "C-3"], items.Select(i => i.GetProperty("financeSourceNumber").GetString()));
    }

    [Fact]
    public async Task Budget_is_created_updated_and_read()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var url = $"/finances/{source}/sub-departments";

        var response = await SendAsync(HttpMethod.Post, url, new CreateFinanceSubDepartmentRequest(source, 2, 1, 2, 3));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await ReadAsync(response);
        Assert.Equal((1, 2, 3), Amounts(item, "total"));
        var id = item.GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, url + "/3", new UpdateFinanceSubDepartmentRequest(id, source, 3, 4, 5, 6)));
        Assert.Equal((4, 5, 6), Amounts(await ReadAsync(await SendAsync(HttpMethod.Get, url + "/3")), "total"));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(HttpMethod.Get, url + "/2"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await GetStatusAsync(HttpMethod.Put, url + "/1", new UpdateFinanceSubDepartmentRequest(id, source, 3, 4, 5, 6)));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-030")]
    public async Task New_budget_belongs_to_the_source_of_the_route()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var other = Db.Data.AddFinanceSource("FS-2").Id;

        Assert.NotEqual(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, $"/finances/{source}/sub-departments",
            new CreateFinanceSubDepartmentRequest(other, 2, 1, 2, 3)));
    }

    [Fact, Trait("Bug", "BUG-026")]
    public async Task Budget_is_not_lowered_below_the_spent_amount()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source).Id;
        Db.Data.AddOrder(id);

        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/finances/{source}/sub-departments/1",
            new UpdateFinanceSubDepartmentRequest(id, source, 1, 500, 19, 500)), "TotalMaterials");
    }

    /// <summary>100 are spent on every type.</summary>
    [Theory, Trait("Bug", "BUG-026")]
    [InlineData(500, 100, true)]
    [InlineData(500, 99.99, false)]
    [InlineData(500, 0, false)]
    [InlineData(50, 50, true)]
    [InlineData(50, 60, true)]
    [InlineData(50, 49, false)]
    public async Task Budget_can_be_kept_or_raised_when_too_much_is_spent(decimal total, decimal newTotal, bool expected)
    {
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source, total: total).Id;
        foreach (var type in Enum.GetValues<OrderType>())
        {
            Db.Data.AddOrder(id, o => (o.Type, o.OnePrice, o.Amount) = (type, 100, 1));
        }

        foreach (var request in new UpdateFinanceSubDepartmentRequest[]
                 {
                     new(id, source, 1, newTotal, 500, 500), new(id, source, 1, 500, newTotal, 500), new(id, source, 1, 500, 500, newTotal)
                 })
        {
            Db.Data.Use(c =>
            {
                var budget = c.FinanceSubDepartments.Single(f => f.Id == id);
                return budget.TotalEquipment = budget.TotalMaterials = budget.TotalServices = total;
            });
            Assert.Equal(expected ? HttpStatusCode.Accepted : HttpStatusCode.BadRequest,
                await GetStatusAsync(HttpMethod.Put, $"/finances/{source}/sub-departments/1", request));
        }
    }

    [Fact, Trait("Bug", "BUG-028")]
    public async Task Pages_ordered_by_department_contain_every_budget_once()
    {
        var source = Db.Data.AddFinanceSource().Id;
        foreach (var subDepartment in new[] { 3, 2, 1 })
        {
            Db.Data.AddFinanceSubDepartment(source, subDepartment, 100);
        }

        var ids = new List<int>();
        for (var page = 1; page <= 3; page++)
        {
            ids.AddRange((await GetListAsync($"/finances/{source}/sub-departments?order=Department&desc=true&offset=1&page={page}"))
                .Select(i => i.GetProperty("subDepartmentId").GetInt32()));
        }

        Assert.Equal([3, 2, 1], ids);
    }

    [Fact]
    public async Task Delete_also_deletes_the_orders()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var (id, otherId) = (Db.Data.AddFinanceSubDepartment(source).Id, Db.Data.AddFinanceSubDepartment(source, 2).Id);
        var (order, otherOrder) = (Db.Data.AddOrder(id).Id, Db.Data.AddOrder(otherId).Id);

        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/finances/{source}/sub-departments/1"));
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/finances/{source}/sub-departments/1"));

        Assert.Equal((true, false), (Db.Data.Find<FinanceSubDepartment>(id)!.Deleted, Db.Data.Find<FinanceSubDepartment>(otherId)!.Deleted));
        Assert.Equal((true, false), (Db.Data.Find<Order>(order)!.Deleted, Db.Data.Find<Order>(otherOrder)!.Deleted));
    }
}
