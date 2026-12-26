using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Core.Persistence;
using Promasy.Core.Resources;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Domain.Organizations;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Orders.Interfaces;
using Promasy.Modules.Orders.Models;
using Promasy.Modules.Orders.Repositories;
using Promasy.Tests.Common;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Orders.UnitTests;

/// <summary>
/// Endpoints of the module with its real validators and repositories. There is a budget of 500 for each type of orders
/// in the sub-departments 1, 2 and 3. The rules of other modules are replaced.
/// </summary>
public abstract class OrdersTestBase : IAsyncLifetime
{
    protected readonly SqliteDatabase Db = new();
    private protected readonly IOrderExporter Exporter = Substitute.For<IOrderExporter>();
    protected ModuleTestHost Host = null!;
    protected int SourceId;
    protected int[] Budgets = [];
    protected int UnitId;
    protected int CpvId;

    protected int Budget => Budgets[0];

    public async ValueTask InitializeAsync()
    {
        SourceId = Db.Data.AddFinanceSource(total: 1500).Id;
        Budgets = new[] { 1, 2, 3 }.Select(d => Db.Data.AddFinanceSubDepartment(SourceId, d).Id).ToArray();
        UnitId = Db.Data.AddUnit().Id;
        CpvId = Db.Data.AddCpv().Id;

        var budgets = CreateRules<FinanceSubDepartment>();
        budgets.IsSameDepartmentAsync(0, 0, default).ReturnsForAnyArgs(c =>
            Db.Data.Use(d => d.FinanceSubDepartments.Any(f => f.Id == c.ArgAt<int>(0) && f.SubDepartment.DepartmentId == c.ArgAt<int>(1))));
        budgets.IsSameSubDepartmentAsync(0, 0, default).ReturnsForAnyArgs(c =>
            Db.Data.Use(d => d.FinanceSubDepartments.Any(f => f.Id == c.ArgAt<int>(0) && f.SubDepartmentId == c.ArgAt<int>(1))));
        var departments = CreateRules<Department>();
        departments.IsSameDepartmentAsync(0, 0, default).ReturnsForAnyArgs(c => c.ArgAt<int>(0) == c.ArgAt<int>(1));

        Host = await ModuleTestHost.StartAsync(new OrdersModule(), s => s
            .AddSingleton(budgets)
            .AddSingleton(departments)
            .AddSingleton(CreateRules<Unit>())
            .AddSingleton(CreateRules<Manufacturer>())
            .AddSingleton(CreateRules<Supplier>())
            .AddSingleton(CreateRules<ReasonForSupplierChoice>())
            .AddSingleton(Exporter)
            .AddScoped<IOrdersRepository>(_ => Open())
            .AddScoped<IOrderRules>(_ => Open())
            .AddScoped<IOrderGroupRepository>(_ => new OrderGroupRepository(Db.Open()))
            .AddScoped<IEmployeeRules>(_ => new EmployeeRepository(Db.Open())));
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        Db.Dispose();
    }

    private protected OrdersRepository Open() => new(Db.Open(), Host.User, new KeyLocalizer<SharedResource>());

    private IRules<T> CreateRules<T>() where T : class, IBaseEntity
    {
        var rules = Substitute.For<IRules<T>>();
        rules.IsExistsAsync(0, default).ReturnsForAnyArgs(c => Db.Data.Use(d => d.Set<T>().Any(e => e.Id == c.ArgAt<int>(0))));
        return rules;
    }

    protected CreateOrderRequest NewOrder() => new("Paper A4", null, 10, 2, OrderType.Material, null, null, UnitId, CpvId, Budget, null, null, null);

    protected static UpdateOrderRequest ToUpdate(int id, CreateOrderRequest r) => new(id, r.Description, r.CatNum, r.OnePrice, r.Amount,
        r.Type, r.Kekv, r.ProcurementStartDate, r.UnitId, r.CpvId, r.FinanceSubDepartmentId, r.ManufacturerId, r.SupplierId, r.ReasonId);

    /// <summary>Adds an order of the given total, 20 by default.</summary>
    protected int AddOrder(int budget, decimal total = 20, OrderType type = OrderType.Material, int creatorId = 1, Action<Order>? configure = null) =>
        Db.Data.AddOrder(budget, o =>
        {
            (o.OnePrice, o.Amount, o.Type, o.UnitId, o.CpvId) = (total, 1, type, UnitId, CpvId);
            configure?.Invoke(o);
        }, creatorId: creatorId).Id;

    protected Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => Host.SendAsync(role, method, "/api/orders" + url, body);

    protected async Task<HttpStatusCode> GetStatusAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => (await SendAsync(method, url, body, role)).StatusCode;

    protected static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    protected async Task<JsonElement> GetAsync(string url)
    {
        var response = await SendAsync(HttpMethod.Get, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    protected static IEnumerable<int> Ids(JsonElement list) =>
        list.GetProperty("collection").EnumerateArray().Select(i => i.GetProperty("id").GetInt32());

    protected static async Task AssertInvalidAsync(HttpResponseMessage response, string property)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(property, (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }
}
