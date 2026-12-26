using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Domain.Employees;
using Promasy.Domain.Orders;
using Promasy.Modules.Dashboard.Dtos;
using Promasy.Modules.Dashboard.Interfaces;
using Promasy.Modules.Dashboard.Repositories;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Dashboard.UnitTests;

public class DashboardTests : IDisposable
{
    private static readonly int Year = DateTime.UtcNow.Year;
    private readonly SqliteDatabase _db = new();
    private readonly int _budgetId;

    public DashboardTests()
    {
        _budgetId = _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource(year: Year).Id).Id;
    }

    public void Dispose() => _db.Dispose();

    private DashboardRepository Open() => new(_db.Open());

    private void SetCreatedDate(int orderId, DateTime date) => _db.Data.Use(c =>
        c.Orders.Where(o => o.Id == orderId).ExecuteUpdate(s => s.SetProperty(o => o.CreatedDate, date)));

    [Fact]
    public async Task Orders_are_counted_by_their_creation_year()
    {
        _db.Data.AddOrder(_budgetId);
        SetCreatedDate(_db.Data.AddOrder(_budgetId).Id, new DateTime(Year - 1, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        SetCreatedDate(_db.Data.AddOrder(_budgetId).Id, new DateTime(Year - 1, 12, 31, 23, 59, 59, DateTimeKind.Utc));

        // the period is not compared here: in January it includes the order of 31 December
        Assert.Equal(1, (await Open().GetOrdersCountAsync(Year)).CountTotal);
        Assert.Equal(new DashboardCountsDto<int>(2, 0), await Open().GetOrdersCountAsync(Year - 1));
        Assert.Equal(new DashboardCountsDto<int>(0, 0), await Open().GetOrdersCountAsync(Year - 2));
    }

    [Fact]
    public async Task Period_is_the_last_month()
    {
        Assert.SkipWhen(DateTime.UtcNow.Month < 3, "There is no older date in the current year");
        _db.Data.AddOrder(_budgetId);
        SetCreatedDate(_db.Data.AddOrder(_budgetId).Id, DateTime.UtcNow.AddMonths(-1).AddDays(-1));

        Assert.Equal(new DashboardCountsDto<int>(2, 1), await Open().GetOrdersCountAsync(Year));
    }

    [Theory]
    [InlineData(OrderType.Material, 480, -20)]
    [InlineData(OrderType.Equipment, 470, -30)]
    [InlineData(OrderType.Service, 500, 0)]
    public async Task Funding_is_calculated_by_type(OrderType type, int expectedLeft, int expectedSpent)
    {
        _db.Data.AddOrder(_budgetId);
        _db.Data.AddOrder(_budgetId, o => (o.Type, o.Amount) = (OrderType.Equipment, 3));

        Assert.Equal(new DashboardCountsDto<decimal>(expectedLeft, expectedSpent), await Open().GetFundingLeftAsync(type, Year));
    }

    [Fact]
    public async Task Funding_of_a_year_without_budgets_is_zero()
    {
        Assert.Equal(new DashboardCountsDto<decimal>(0, 0), await Open().GetFundingLeftAsync(OrderType.Material, Year - 1));
    }

    [Fact]
    public async Task Unknown_type_is_refused()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Open().GetFundingLeftAsync(0, Year));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-013")]
    public async Task Spending_of_the_last_month_is_returned_when_nothing_is_left()
    {
        _db.Data.AddOrder(_budgetId, o => o.Amount = 50);

        Assert.Equal(new DashboardCountsDto<decimal>(0, -500), await Open().GetFundingLeftAsync(OrderType.Material, Year));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-014")]
    public async Task Budget_belongs_to_the_year_of_its_finance_source()
    {
        // entered now for the next year
        _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource("FS-2", year: Year + 1).Id);

        Assert.Equal(500, (await Open().GetFundingLeftAsync(OrderType.Material, Year)).CountTotal);
        Assert.Equal(500, (await Open().GetFundingLeftAsync(OrderType.Material, Year + 1)).CountTotal);
    }

    [Fact]
    public async Task Endpoints_need_a_user_and_a_year()
    {
        await using var host = await ModuleTestHost.StartAsync(new DashboardModule(),
            s => s.AddScoped<IDashboardRepository>(_ => Open()));

        Assert.Equal(HttpStatusCode.OK, await GetAsync($"orders-count?year={Year}"));
        Assert.Equal(HttpStatusCode.OK, await GetAsync($"funding-left?year={Year}&type=1"));
        Assert.Equal(HttpStatusCode.BadRequest, await GetAsync("orders-count"));
        Assert.Equal(HttpStatusCode.BadRequest, await GetAsync($"funding-left?year={Year}"));
        host.User.Authenticated = false;
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync($"orders-count?year={Year}"));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync($"funding-left?year={Year}&type=1"));

        async Task<HttpStatusCode> GetAsync(string url) =>
            (await host.SendAsync(RoleName.User, HttpMethod.Get, $"/api/dashboard/{url}")).StatusCode;
    }
}
