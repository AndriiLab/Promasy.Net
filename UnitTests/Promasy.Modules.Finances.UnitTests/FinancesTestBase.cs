using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Domain.Employees;
using Promasy.Domain.Finances;
using Promasy.Domain.Organizations;
using Promasy.Modules.Finances.Interfaces;
using Promasy.Modules.Finances.Models;
using Promasy.Modules.Finances.Repositories;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Finances.UnitTests;

/// <summary>
/// Endpoints of the module with its real validators and repositories.
/// </summary>
public abstract class FinancesTestBase : IAsyncLifetime
{
    protected static readonly CreateFinanceSourceRequest NewSource = new("N-1", "Name", FinanceFundType.CommonFund,
        new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31), "1234567", 100, 200, 300);

    protected readonly SqliteDatabase Db = new();
    protected ModuleTestHost Host = null!;

    public async ValueTask InitializeAsync()
    {
        var subDepartments = Substitute.For<IRules<SubDepartment>>();
        subDepartments.IsExistsAsync(0, default).ReturnsForAnyArgs(c => c.ArgAt<int>(0) is >= 1 and <= 3);
        subDepartments.IsSameDepartmentAsync(0, 0, default)
            .ReturnsForAnyArgs(c => c.ArgAt<int>(1) == (c.ArgAt<int>(0) <= 2 ? 1 : 2));
        Host = await ModuleTestHost.StartAsync(new FinancesModule(), s => s
            .AddSingleton(subDepartments)
            .AddSingleton(Substitute.For<IRules<Department>>())
            .AddScoped<IFinanceSourcesRepository>(_ => OpenSources())
            .AddScoped<IFinanceSourceRules>(_ => OpenSources())
            .AddScoped<IFinanceSubDepartmentsRepository>(_ => OpenBudgets())
            .AddScoped<IFinanceSubDepartmentRules>(_ => OpenBudgets()));
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        Db.Dispose();
    }

    private protected FinanceSourcesRepository OpenSources() => new(Db.Open(), Host.User);
    private protected FinanceSubDepartmentsRepository OpenBudgets() => new(Db.Open(), Host.User);

    protected Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => Host.SendAsync(role, method, "/api" + url, body);

    protected async Task<HttpStatusCode> GetStatusAsync(HttpMethod method, string url, object? body = null,
        RoleName role = RoleName.Administrator) => (await SendAsync(method, url, body, role)).StatusCode;

    protected static Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    protected async Task<JsonElement[]> GetListAsync(string url)
    {
        var response = await SendAsync(HttpMethod.Get, url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadAsync(response)).GetProperty("collection").EnumerateArray().ToArray();
    }

    protected static (decimal Equipment, decimal Materials, decimal Services) Amounts(JsonElement item, string prefix) =>
        (item.GetProperty(prefix + "Equipment").GetDecimal(), item.GetProperty(prefix + "Materials").GetDecimal(),
            item.GetProperty(prefix + "Services").GetDecimal());

    protected static async Task AssertInvalidAsync(HttpResponseMessage response, string property)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(property, (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }

    protected static UpdateFinanceSourceRequest ToUpdate(int id, CreateFinanceSourceRequest r) => new(id, r.Number, r.Name,
        r.FundType, r.Start, r.End, r.Kpkvk, r.TotalEquipment, r.TotalMaterials, r.TotalServices);

    protected static string Text(int length) => new('a', length);
}
