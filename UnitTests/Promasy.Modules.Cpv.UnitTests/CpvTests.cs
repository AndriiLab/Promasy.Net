using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Domain.Employees;
using Promasy.Modules.Cpv.Dtos;
using Promasy.Modules.Cpv.Interfaces;
using Promasy.Modules.Cpv.Models;
using Promasy.Modules.Cpv.Repositories;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Cpv.UnitTests;

/// <summary>
/// Search by description is not covered here, it uses the full-text search of PostgreSQL.
/// </summary>
public class CpvTests : IDisposable
{
    private readonly SqliteDatabase _db = new();
    private readonly int _division;

    public CpvTests()
    {
        _division = _db.Data.AddCpv("33000000-0", 1).Id;
        var group = _db.Data.AddCpv("33600000-6", 2, parentId: _division).Id;
        _db.Data.AddCpv("33610000-9", 3, parentId: group);
        _db.Data.AddCpv("33690000-3", 3, parentId: group);
        _db.Data.AddCpv("30000000-9", 1);
        _db.Data.AddCpv("30100000-0", 2);
        _db.Data.AddCpv("30190000-7", 3);
        _db.Data.AddCpv("03000000-1", 1);
    }

    public void Dispose() => _db.Dispose();

    private async Task<string[]> SearchAsync(int? parentId = null, int? id = null, string? search = null) =>
        (await new CpvsRepository(_db.Open()).GetCpvsAsync(new GetCpvsRequest(parentId, id, search)))
        .Select(c => c.Code).Order().ToArray();

    [Fact]
    public async Task Without_parameters_the_first_level_is_returned()
    {
        Assert.Equal(["03000000-1", "30000000-9", "33000000-0"], await SearchAsync());
    }

    [Fact]
    public async Task Id_goes_before_the_parent_and_the_parent_before_the_search()
    {
        Assert.Equal(["33000000-0"], await SearchAsync(_division, _division, "336"));
        Assert.Equal(["33600000-6"], await SearchAsync(_division, search: "3361"));
    }

    [Theory]
    [InlineData("33", "33000000-0")]
    [InlineData("336", "33600000-6")]
    [InlineData("33600000-6", "33600000-6")]
    [InlineData("3361", "33610000-9")]
    [InlineData("03", "03000000-1")]
    [InlineData("99", null)]
    public async Task Search_by_code_returns_the_level_of_the_code(string search, string? expected)
    {
        Assert.Equal(expected is null ? [] : [expected], await SearchAsync(search: search));
    }

    [Theory, Trait("Bug", "BUG-012")]
    [InlineData("30", "30000000-9")]
    [InlineData("301", "30100000-0")]
    [InlineData("30190000-7", "30190000-7")]
    [InlineData("30190000", "30190000-7")]
    [InlineData("30000000-9", "30000000-9")]
    [InlineData("3010", "30100000-0")]
    [InlineData("03000000-1", "03000000-1")]
    public async Task Search_by_code_works_for_codes_with_zeros_inside(string search, string expected)
    {
        Assert.Equal([expected], await SearchAsync(search: search));
    }

    [Fact]
    public async Task Cpv_is_found_by_its_code()
    {
        var cpv = await new CpvsRepository(_db.Open()).GetCpvByCodeAsync("33600000-6");

        Assert.Equal(new CpvDto(2, "33600000-6", "English 33600000-6", "Ukrainian 33600000-6", 2, false, _division), cpv);
        Assert.Null(await new CpvsRepository(_db.Open()).GetCpvByCodeAsync("33600000"));
    }

    [Fact]
    public async Task Endpoints_return_the_cpvs()
    {
        await using var host = await ModuleTestHost.StartAsync(new CpvModule(),
            s => s.AddScoped<ICpvsRepository>(_ => new CpvsRepository(_db.Open())));

        Assert.Equal(3, (await (await GetAsync("")).Content.ReadFromJsonAsync<CpvDto[]>(TestContext.Current.CancellationToken))!.Length);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/33600000-6")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("/99999999-9")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync("/336")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync("?parentId=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"?search={new string('a', 301)}")).StatusCode);
        host.User.Authenticated = false;
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/33600000-6")).StatusCode);

        Task<HttpResponseMessage> GetAsync(string url) => host.SendAsync(RoleName.User, HttpMethod.Get, "/api/cpv" + url);
    }
}
