using Microsoft.EntityFrameworkCore;
using Promasy.Modules.Core.Pagination;
using Promasy.Modules.Core.Requests;
using Promasy.Modules.Core.Responses;
using Promasy.Tests.Common.Database;

namespace Promasy.Modules.Core.UnitTests;

public class PaginationTests : IDisposable
{
    private readonly SqliteDatabase _db = new();

    public PaginationTests()
    {
        foreach (var name in new[] { "C", "A", "D", "B", "E" })
        {
            _db.Data.AddUnit(name);
        }
    }

    public void Dispose() => _db.Dispose();

    private Task<PagedResponse<string>> GetAsync(PagedRequest request) =>
        _db.Open().Units.AsNoTracking().PaginateAsync(request, u => u.Name);

    [Theory]
    [InlineData(1, "CA")]
    [InlineData(2, "DB")]
    [InlineData(3, "E")]
    [InlineData(4, "")]
    public async Task Pages_are_ordered_by_id_by_default(int page, string expected)
    {
        var response = await GetAsync(new PagedRequest(page, 2));

        Assert.Equal(expected, string.Concat(response.Collection));
        Assert.Equal((page, 5), (response.Page, response.Total));
    }

    [Theory]
    [InlineData("Name", false, "ABC")]
    [InlineData("Name", true, "EDC")]
    [InlineData("", true, "EBD")]
    public async Task Order_can_be_changed(string orderBy, bool isDescending, string expected)
    {
        var response = await GetAsync(new PagedRequest(1, 3, OrderBy: orderBy, IsDescending: isDescending));

        Assert.Equal(expected, string.Concat(response.Collection));
    }

    [Fact]
    public async Task Empty_result_keeps_the_page()
    {
        var response = await _db.Open().Units.Where(u => u.Name == "X").PaginateAsync(new PagedRequest(3), u => u.Name);

        Assert.Equal((3, 0), (response.Page, response.Total));
        Assert.Empty(response.Collection);
    }

    [Theory, Trait("Bug", "BUG-005")]
    [InlineData("Unknown")]
    [InlineData("name")]
    public async Task Unknown_order_field_does_not_fail_the_request(string orderBy)
    {
        var response = await GetAsync(new PagedRequest(OrderBy: orderBy));

        Assert.Equal(5, response.Total);
        Assert.Equal("CADBE", string.Concat(response.Collection));
    }

    [Theory, Trait("Bug", "BUG-005")]
    [InlineData("Organization")]
    [InlineData("SubDepartments")]
    public async Task References_are_not_an_order_field(string orderBy)
    {
        var response = await _db.Open().Departments.AsNoTracking().PaginateAsync(new PagedRequest(OrderBy: orderBy), d => d.Id);

        Assert.Equal([1, 2], response.Collection);
    }

    [Theory]
    [InlineData(1, 1, null, null, null, true)]
    [InlineData(0, 1, null, null, null, false)]
    [InlineData(1, 0, null, null, null, false)]
    [InlineData(1, 1, 100, 100, 2001, true)]
    [InlineData(1, 1, 101, null, null, false)]
    [InlineData(1, 1, null, 101, null, false)]
    [InlineData(1, 1, null, null, 2000, false)]
    public void Request_is_validated(int page, int offset, int? searchLength, int? orderLength, int? year, bool expected)
    {
        var request = new PagedRequest(page, offset, Text(searchLength), Text(orderLength), Year: year);

        Assert.Equal(expected, new PagedRequestValidator().Validate(request).IsValid);

        static string? Text(int? length) => length is null ? null : new string('a', length.Value);
    }
}
