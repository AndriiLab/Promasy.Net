using System.Net;
using Microsoft.EntityFrameworkCore;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Suppliers;

namespace Promasy.Modules.Orders.UnitTests;

/// <summary>
/// Search by description is not covered here, it uses the full-text search of PostgreSQL.
/// </summary>
public class OrdersTests : OrdersTestBase
{
    [Fact]
    public async Task List_is_filtered_by_type_and_year()
    {
        var order = AddOrder(Budget);
        var equipment = AddOrder(Budget, type: OrderType.Equipment);
        var old = AddOrder(Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("OLD", year: 2024).Id).Id);
        var foreignBudget = Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("ORG", organizationId: 2, creatorId: 4).Id, 4, creatorId: 4).Id;
        Db.Data.AddOrder(foreignBudget, organizationId: 2, creatorId: 4);

        Assert.Equal([order], Ids(await GetAsync("?year=2025&type=1")));
        Assert.Equal([equipment], Ids(await GetAsync("?year=2025")));
        Assert.Equal([old], Ids(await GetAsync("?year=2024&type=1")));
        Assert.Empty(Ids(await GetAsync("?year=2023&type=1")));
    }

    [Theory]
    [InlineData("", 60, null)]
    [InlineData("&department=1", 30, null)]
    [InlineData("&subDepartment=2", 20, null)]
    [InlineData("&department=1&subDepartment=3", 0, null)]
    [InlineData("&finance={0}", 60, null)]
    [InlineData("&finance={0}&department=1", 30, 970)]
    [InlineData("&finance={0}&department=1&subDepartment=2", 20, 480)]
    [InlineData("&finance={0}&subDepartment=3", 30, 470)]
    public async Task List_shows_spent_and_left_amounts(string query, int spent, int? left)
    {
        AddOrder(Budgets[0], 10);
        AddOrder(Budgets[1]);
        AddOrder(Budgets[2], 30);

        var list = await GetAsync("?offset=1&year=2025&type=1" + string.Format(query, SourceId));

        Assert.Equal(spent, list.GetProperty("spentAmount").GetDecimal());
        Assert.Equal(left, list.GetProperty("leftAmount").ValueKind == System.Text.Json.JsonValueKind.Null ? null : (int?)list.GetProperty("leftAmount").GetDecimal());
    }

    [Theory]
    [InlineData(OrderType.Material, 490)]
    [InlineData(OrderType.Equipment, 480)]
    [InlineData(OrderType.Service, 470)]
    public async Task Left_amount_depends_on_the_type(OrderType type, int left)
    {
        AddOrder(Budget, 10);
        AddOrder(Budget, 20, OrderType.Equipment);
        AddOrder(Budget, 30, OrderType.Service);

        Assert.Equal(left, (await GetAsync($"?type={(int)type}&finance={SourceId}&subDepartment=1")).GetProperty("leftAmount").GetDecimal());
    }

    [Fact]
    public async Task List_shows_the_last_status()
    {
        var id = AddOrder(Budget, creatorId: 2);
        Db.Data.Use(c => c.OrderStatuses.ExecuteUpdate(s => s.SetProperty(e => e.CreatedDate, DateTime.UtcNow.AddDays(-1))));
        Db.Data.Add(new OrderStatusHistory { OrderId = id, Status = OrderStatus.Received });

        var item = (await GetAsync("?year=2025&type=1")).GetProperty("collection")[0];

        Assert.Equal((int)OrderStatus.Received, item.GetProperty("status").GetInt32());
        Assert.Equal((2, "Last2 F.M.", 1, 1), (item.GetProperty("creatorId").GetInt32(), item.GetProperty("editor").GetString(),
            item.GetProperty("subDepartmentId").GetInt32(), item.GetProperty("departmentId").GetInt32()));
    }

    [Fact]
    public async Task Order_is_created_and_updated_with_all_values()
    {
        var manufacturer = Db.Data.Add(new Manufacturer { Name = "M", OrganizationId = 1 }).Id;
        var supplier = Db.Data.Add(new Supplier { Name = "S", OrganizationId = 1 }).Id;
        var reason = Db.Data.Add(new ReasonForSupplierChoice { Name = "R", OrganizationId = 1 }).Id;
        var request = NewOrder() with
        {
            CatNum = "PH-7", Amount = 1.5m, Kekv = "2210", ProcurementStartDate = new DateOnly(2025, 5, 6),
            ManufacturerId = manufacturer, SupplierId = supplier, ReasonId = reason
        };

        var response = await SendAsync(HttpMethod.Post, "", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await ReadAsync(response);
        var id = item.GetProperty("id").GetInt32();
        Assert.Equal((15m, "M", "S", "R", "Piece", "30190000-7", "FS-1", "Sub-department 1", "Department 1"),
            (item.GetProperty("total").GetDecimal(), Name("manufacturer"), Name("supplier"), Name("reason"), Name("unit"),
                item.GetProperty("cpv").GetProperty("code").GetString(), item.GetProperty("financeSubDepartment").GetProperty("financeSourceNumber").GetString(),
                Name("subDepartment"), Name("department")));
        AssertStored(request);
        Assert.Equal([OrderStatus.Created], Db.Data.Use(c => c.OrderStatuses.Where(s => s.OrderId == id).Select(s => s.Status).ToList()));

        var changed = new Models.CreateOrderRequest("Pens", null, 3, 4, OrderType.Service, null, null, Db.Data.AddUnit("Box").Id,
            Db.Data.AddCpv("30190000-8").Id, Budgets[1], null, null, null);
        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, $"/{id}", ToUpdate(id, changed)));
        AssertStored(changed);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, (await GetAsync($"/{id}")).GetProperty("supplier").ValueKind);

        string? Name(string property) => item.GetProperty(property).GetProperty("name").GetString();

        void AssertStored(Models.CreateOrderRequest expected)
        {
            var o = Db.Data.Find<Order>(id)!;
            Assert.Equal(expected, new Models.CreateOrderRequest(o.Description, o.CatNum, o.OnePrice, o.Amount, o.Type, o.Kekv,
                o.ProcurementStartDate, o.UnitId, o.CpvId, o.FinanceSubDepartmentId, o.ManufacturerId, o.SupplierId, o.ReasonId));
        }
    }

    [Fact]
    public async Task Delete_returns_the_money_to_the_budget()
    {
        var id = AddOrder(Budget, 500);
        Assert.False(await Open().IsSufficientFundsAsync(Budget, 1, OrderType.Material, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/{id}"));
        Assert.Equal(HttpStatusCode.NoContent, await GetStatusAsync(HttpMethod.Delete, $"/{id}"));

        Assert.True(Db.Data.Find<Order>(id)!.Deleted);
        Assert.True(Db.Data.Use(c => c.OrderStatuses.IgnoreQueryFilters().AsNoTracking().Single(s => s.OrderId == id)).Deleted);
        Assert.True(await Open().IsSufficientFundsAsync(Budget, 500, OrderType.Material, TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(HttpMethod.Get, $"/{id}"));
    }

    [Fact]
    public async Task Update_needs_the_same_id_and_ignores_missing_orders_in_the_repository()
    {
        var id = AddOrder(Budget);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, await GetStatusAsync(HttpMethod.Put, "/99", ToUpdate(id, NewOrder())));
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, "/99", ToUpdate(99, NewOrder())), "Id");
        await Open().UpdateAsync(new Dtos.UpdateOrderDto(99, "a", null, 1, 1, OrderType.Material, null, null, UnitId, CpvId, Budget, null, null, null));
    }

    [Fact]
    public async Task Suggestions_are_found_by_the_catalogue_number()
    {
        var manufacturer = Db.Data.Add(new Manufacturer { Name = "Deleted", OrganizationId = 1, Deleted = true }).Id;
        var first = AddOrder(Budget, configure: o => (o.CatNum, o.ManufacturerId) = ("PH-7", manufacturer));
        var second = AddOrder(Budgets[2], configure: o => o.CatNum = "ph-70");
        AddOrder(Budget, configure: o => o.CatNum = "X");
        AddOrder(Budget, configure: o => (o.CatNum, o.Deleted) = ("PH-7", true));

        var list = await GetAsync("/suggestions?cat=PH-7");
        Assert.Equal([first, second], Ids(list));
        Assert.Equal("Deleted", list.GetProperty("collection")[0].GetProperty("manufacturer").GetProperty("name").GetString());
        Assert.Equal([second], Ids(await GetAsync($"/suggestions?cat=PH-7&exclude={first}")));
    }

    [Fact]
    public async Task Suggestions_do_not_contain_orders_of_other_organizations()
    {
        var budget = Db.Data.AddFinanceSubDepartment(Db.Data.AddFinanceSource("ORG", organizationId: 2, creatorId: 4).Id, 4, creatorId: 4).Id;
        Db.Data.AddOrder(budget, o => o.CatNum = "PH-7", 2, 4);

        Assert.Empty(Ids(await GetAsync("/suggestions?cat=PH-7")));
    }
}
