using System.Net;
using Promasy.Core.Exceptions;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Orders.Dtos;
using Promasy.Modules.Orders.Models;

namespace Promasy.Modules.Orders.UnitTests;

public class OrderValidationTests : OrdersTestBase
{
    public static TheoryData<string, Func<CreateOrderRequest, CreateOrderRequest>> InvalidOrders => new()
    {
        { "Description", r => r with { Description = "" } },
        { "Description", r => r with { Description = "ab" } },
        { "Description", r => r with { Description = Text(1001) } },
        { "CatNum", r => r with { CatNum = Text(301) } },
        { "OnePrice", r => r with { OnePrice = 0 } },
        { "Amount", r => r with { Amount = 0 } },
        { "Type", r => r with { Type = 0 } },
        { "Type", r => r with { Type = (OrderType)4 } },
        { "Kekv", r => r with { Kekv = Text(101) } },
        { "UnitId", r => r with { UnitId = 99 } },
        { "CpvId", r => r with { CpvId = 99 } },
        { "FinanceSubDepartmentId", r => r with { FinanceSubDepartmentId = 99 } },
        { "ManufacturerId", r => r with { CatNum = "A" } },
        { "ManufacturerId.Value", r => r with { ManufacturerId = 99 } },
        { "SupplierId", r => r with { ReasonId = 1 } },
        { "SupplierId.Value", r => r with { SupplierId = 99, ReasonId = 1 } },
        { "ReasonId", r => r with { SupplierId = 1 } },
        { "ReasonId.Value", r => r with { SupplierId = 1, ReasonId = 99 } }
    };

    [Theory]
    [MemberData(nameof(InvalidOrders), DisableDiscoveryEnumeration = true)]
    public async Task Order_is_validated(string property, Func<CreateOrderRequest, CreateOrderRequest> change)
    {
        Db.Data.Add(new Manufacturer { Name = "M", OrganizationId = 1 });
        Db.Data.Add(new Supplier { Name = "S", OrganizationId = 1 });
        Db.Data.Add(new ReasonForSupplierChoice { Name = "R", OrganizationId = 1 });
        var id = AddOrder(Budget);
        var request = change(NewOrder());

        await AssertPropertyAsync(await SendAsync(HttpMethod.Post, "", request));
        await AssertPropertyAsync(await SendAsync(HttpMethod.Put, $"/{id}", ToUpdate(id, request)));

        async Task AssertPropertyAsync(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var names = (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).ToList();
            Assert.True(names.Any(n => property.StartsWith(n) && n != ""), $"{property} is not in {string.Join(", ", names)}");
        }
    }

    [Theory]
    [InlineData(3, false, false)]
    [InlineData(3, true, true)]
    [InlineData(4, false, true)]
    public async Task Only_detailed_cpv_can_be_used(int level, bool isTerminal, bool expected)
    {
        var id = Db.Data.AddCpv("1", level, isTerminal).Id;

        Assert.Equal(expected, await Open().IsCpvCanBeUsedAsync(id, TestContext.Current.CancellationToken));
    }

    /// <summary>The budget is 500, 100 of them are spent on every type.</summary>
    [Theory]
    [InlineData(OrderType.Material, 400, true)]
    [InlineData(OrderType.Material, 400.01, false)]
    [InlineData(OrderType.Equipment, 400, true)]
    [InlineData(OrderType.Equipment, 400.01, false)]
    [InlineData(OrderType.Service, 400, true)]
    [InlineData(OrderType.Service, 400.01, false)]
    public async Task New_order_fits_into_the_budget(OrderType type, decimal price, bool expected)
    {
        foreach (var t in Enum.GetValues<OrderType>())
        {
            AddOrder(Budget, 100, t);
        }

        var response = await SendAsync(HttpMethod.Post, "", NewOrder() with { Type = type, OnePrice = price, Amount = 1 });

        Assert.Equal(expected ? HttpStatusCode.Created : HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>The order takes 100 and another one 100 of 500, so 400 are available when the type and budget stay.</summary>
    [Theory]
    [InlineData(OrderType.Material, 0, 400, true)]
    [InlineData(OrderType.Material, 0, 400.01, false)]
    [InlineData(OrderType.Material, 0, 50, true)]
    [InlineData(OrderType.Equipment, 0, 500, true)]
    [InlineData(OrderType.Equipment, 0, 500.01, false)]
    [InlineData(OrderType.Service, 0, 500, true)]
    [InlineData(OrderType.Service, 0, 500.01, false)]
    [InlineData(OrderType.Material, 1, 500, true)]
    [InlineData(OrderType.Material, 1, 500.01, false)]
    public async Task Changed_order_fits_into_the_budget(OrderType type, int budget, decimal price, bool expected)
    {
        AddOrder(Budget, 100);
        var id = AddOrder(Budget, 100);

        var response = await SendAsync(HttpMethod.Put, $"/{id}", ToUpdate(id, NewOrder() with
            { Type = type, OnePrice = price, Amount = 1, FinanceSubDepartmentId = Budgets[budget] }));

        Assert.Equal(expected ? HttpStatusCode.Accepted : HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>The repository checks the budget again, another order may have been saved after the validation.</summary>
    [Fact]
    public async Task Repository_refuses_an_exceeded_budget_and_changes_nothing()
    {
        var id = AddOrder(Budget, 100);

        await Assert.ThrowsAnyAsync<Exception>(() => ExceedAsync(null));
        await Assert.ThrowsAnyAsync<Exception>(() => ExceedAsync(id));

        Assert.Equal([100m], Db.Data.Use(c => c.Orders.Select(o => o.OnePrice).ToList()));
    }

    [Fact, Trait("Bug", "BUG-036")]
    public async Task Exceeded_budget_is_explained()
    {
        var id = AddOrder(Budget, 100);

        Assert.Equal("Insufficient funds for the order", (await Assert.ThrowsAsync<RepositoryException>(() => ExceedAsync(null))).Message);
        Assert.Equal("Insufficient funds for the order", (await Assert.ThrowsAsync<RepositoryException>(() => ExceedAsync(id))).Message);
    }

    private Task ExceedAsync(int? id) => id is null
        ? Open().CreateAsync(new CreateOrderDto("New", null, 401, 1, OrderType.Material, null, null, UnitId, CpvId, Budget, null, null, null))
        : Open().UpdateAsync(new UpdateOrderDto(id.Value, "New", null, 501, 1, OrderType.Material, null, null, UnitId, CpvId, Budget, null, null, null));

    [Fact, Trait("Bug", "BUG-032")]
    public async Task Exceeded_budget_of_another_type_does_not_matter()
    {
        AddOrder(Budget, 501, OrderType.Equipment);

        Assert.Equal(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, "", NewOrder()));
    }

    [Fact, Trait("Bug", "BUG-032")]
    public async Task Order_can_be_lowered_in_an_exceeded_budget()
    {
        AddOrder(Budget, 501);
        var id = AddOrder(Budget, 100);

        Assert.Equal(HttpStatusCode.Accepted, await GetStatusAsync(HttpMethod.Put, $"/{id}", ToUpdate(id, NewOrder())));
    }

    [Theory, Trait("Bug", "BUG-032")]
    [InlineData(100, 0, true)]
    [InlineData(100.01, 0, false)]
    [InlineData(100, 1, false)]
    public async Task Repository_allows_only_orders_which_have_not_grown_in_an_exceeded_budget(decimal price, int oldBudget, bool expected)
    {
        AddOrder(Budget, 501);
        var id = AddOrder(Budgets[oldBudget], 100);

        var update = () => Open().UpdateAsync(new UpdateOrderDto(id, "New", null, price, 1, OrderType.Material, null, null, UnitId, CpvId, Budget, null, null, null));

        if (expected)
        {
            await update();
        }
        else
        {
            await Assert.ThrowsAsync<RepositoryException>(update);
        }

        Assert.Equal(expected ? "New" : "Paper", Db.Data.Find<Order>(id)!.Description);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?offset=0")]
    [InlineData("?type=0")]
    [InlineData("/suggestions")]
    [InlineData("/suggestions?cat=A&page=0")]
    [InlineData("/suggestions?cat=A&offset=0")]
    [InlineData("/suggestions?cat=A&exclude=0")]
    public async Task List_parameters_are_validated(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Get, url));
    }

    private static string Text(int length) => new('a', length);
}
