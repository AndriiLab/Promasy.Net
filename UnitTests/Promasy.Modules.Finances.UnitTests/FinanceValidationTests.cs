using System.Net;
using Promasy.Domain.Finances;
using Promasy.Modules.Finances.Models;

namespace Promasy.Modules.Finances.UnitTests;

public class FinanceValidationTests : FinancesTestBase
{
    public static TheoryData<string, CreateFinanceSourceRequest> InvalidSources => new()
    {
        { "Number", NewSource with { Number = "" } },
        { "Number", NewSource with { Number = Text(101) } },
        { "Name", NewSource with { Name = "" } },
        { "Name", NewSource with { Name = Text(301) } },
        { "Kpkvk", NewSource with { Kpkvk = "" } },
        { "Kpkvk", NewSource with { Kpkvk = Text(11) } },
        { "TotalEquipment", NewSource with { TotalEquipment = -1 } },
        { "TotalMaterials", NewSource with { TotalMaterials = -1 } },
        { "TotalServices", NewSource with { TotalServices = -1 } },
        { "Start", NewSource with { Start = new DateOnly(2026, 1, 1) } }
    };

    [Theory]
    [MemberData(nameof(InvalidSources))]
    public async Task Source_is_validated(string property, CreateFinanceSourceRequest request)
    {
        var id = Db.Data.AddFinanceSource().Id;

        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/finances", request), property);
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/finances/{id}", ToUpdate(id, request)), property);
    }

    [Fact]
    public async Task Number_rule_compares_numbers_of_the_year()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = Db.Data.AddFinanceSource("A-1").Id;

        Assert.False(await OpenSources().IsNumberUniqueAsync("a-1", 2025, ct));
        Assert.True(await OpenSources().IsNumberUniqueAsync("a-1", 2024, ct));
        Assert.True(await OpenSources().IsNumberUniqueAsync("a-1", 2025, id, ct));
        Assert.False(await OpenSources().IsNumberUniqueAsync("a-1", 2025, id + 1, ct));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-025")]
    public async Task Number_of_a_source_is_unique_in_the_year()
    {
        Db.Data.AddFinanceSource("A-1");
        var id = Db.Data.AddFinanceSource("B-2").Id;

        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/finances", NewSource with { Number = "A-1" }), "Number");
        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/finances/{id}", ToUpdate(id, NewSource with { Number = "A-1" })), "Number");
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-025")]
    public async Task Name_of_a_source_can_be_the_number_of_another()
    {
        Db.Data.AddFinanceSource("A-1");

        Assert.Equal(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, "/finances", NewSource with { Name = "A-1" }));
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-031")]
    public async Task Fund_type_must_exist()
    {
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/finances", NewSource with { FundType = (FinanceFundType)99 }), "FundType");
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?offset=0")]
    [InlineData("?year=1999")]
    public async Task List_parameters_are_validated(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Get, "/finances" + query));
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Get, "/finances/1/sub-departments" + query));
    }

    [Theory(Explicit = true), Trait("Bug", "BUG-029")]
    [InlineData("?page=0")]
    [InlineData("?offset=0")]
    public async Task Parameters_of_the_list_by_sub_department_are_validated(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, await GetStatusAsync(HttpMethod.Get, "/departments/1/sub-departments/1/finances" + query));
    }

    /// <summary>1000 in the source, 500 of them are assigned to sub-department 1.</summary>
    [Theory]
    [InlineData(500, 500, 500, null)]
    [InlineData(0, 0, 0, null)]
    [InlineData(500.01, 0, 0, "TotalEquipment")]
    [InlineData(0, 500.01, 0, "TotalMaterials")]
    [InlineData(0, 0, 500.01, "TotalServices")]
    [InlineData(-1, 0, 0, "TotalEquipment")]
    [InlineData(0, -1, 0, "TotalMaterials")]
    [InlineData(0, 0, -1, "TotalServices")]
    public async Task New_budget_fits_into_the_unassigned_amount(decimal equipment, decimal materials, decimal services, string? invalid)
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source);

        var response = await SendAsync(HttpMethod.Post, $"/finances/{source}/sub-departments",
            new CreateFinanceSubDepartmentRequest(source, 2, equipment, materials, services));

        await AssertResultAsync(response, HttpStatusCode.Created, invalid);
    }

    /// <summary>The own 500 can be used again.</summary>
    [Theory]
    [InlineData(700, 700, 700, null)]
    [InlineData(700.01, 0, 0, "TotalEquipment")]
    [InlineData(0, 700.01, 0, "TotalMaterials")]
    [InlineData(0, 0, 700.01, "TotalServices")]
    [InlineData(-1, 0, 0, "TotalEquipment")]
    [InlineData(0, -1, 0, "TotalMaterials")]
    [InlineData(0, 0, -1, "TotalServices")]
    public async Task Changed_budget_fits_into_the_unassigned_amount(decimal equipment, decimal materials, decimal services, string? invalid)
    {
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source).Id;
        Db.Data.AddFinanceSubDepartment(source, 2, 300);

        var response = await SendAsync(HttpMethod.Put, $"/finances/{source}/sub-departments/1",
            new UpdateFinanceSubDepartmentRequest(id, source, 1, equipment, materials, services));

        await AssertResultAsync(response, HttpStatusCode.Accepted, invalid);
    }

    [Fact]
    public async Task Deleted_budget_is_free_again()
    {
        var source = Db.Data.AddFinanceSource().Id;
        Db.Data.AddFinanceSubDepartment(source, 1, 1000);
        await SendAsync(HttpMethod.Delete, $"/finances/{source}/sub-departments/1");

        Assert.Equal(HttpStatusCode.Created, await GetStatusAsync(HttpMethod.Post, $"/finances/{source}/sub-departments",
            new CreateFinanceSubDepartmentRequest(source, 1, 1000, 1000, 1000)));
    }

    [Fact]
    public async Task Budget_needs_existing_items_and_is_unique()
    {
        var source = Db.Data.AddFinanceSource().Id;
        var id = Db.Data.AddFinanceSubDepartment(source).Id;
        Db.Data.AddFinanceSubDepartment(source, 2);

        await AssertInvalidAsync(await CreateAsync(99, 1), "FinanceSourceId");
        await AssertInvalidAsync(await CreateAsync(source, 4), "SubDepartmentId");
        await AssertInvalidAsync(await CreateAsync(source, 1), "SubDepartmentId");
        await AssertInvalidAsync(await UpdateAsync(99, source, 3), "Id");
        await AssertInvalidAsync(await UpdateAsync(id, 99, 3), "FinanceSourceId");
        await AssertInvalidAsync(await UpdateAsync(id, source, 4), "SubDepartmentId");
        await AssertInvalidAsync(await UpdateAsync(id, source, 2), "SubDepartmentId");

        Task<HttpResponseMessage> CreateAsync(int sourceId, int subDepartmentId) => SendAsync(HttpMethod.Post,
            $"/finances/{sourceId}/sub-departments", new CreateFinanceSubDepartmentRequest(sourceId, subDepartmentId, 0, 0, 0));
        Task<HttpResponseMessage> UpdateAsync(int budgetId, int sourceId, int subDepartmentId) => SendAsync(HttpMethod.Put,
            $"/finances/{sourceId}/sub-departments/{subDepartmentId}",
            new UpdateFinanceSubDepartmentRequest(budgetId, sourceId, subDepartmentId, 0, 0, 0));
    }

    private static async Task AssertResultAsync(HttpResponseMessage response, HttpStatusCode success, string? invalid)
    {
        if (invalid is null)
        {
            Assert.Equal(success, response.StatusCode);
        }
        else
        {
            await AssertInvalidAsync(response, invalid);
        }
    }
}
