using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Core.Persistence;
using Promasy.Domain.Employees;
using Promasy.Domain.Suppliers;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Suppliers.Interfaces;
using Promasy.Modules.Suppliers.Repositories;
using Promasy.Tests.Common.Database;
using Promasy.Tests.Common.Hosting;

namespace Promasy.Modules.Suppliers.UnitTests;

/// <summary>
/// Endpoints of the module with its real validators and repository.
/// </summary>
public class SuppliersModuleTests : IAsyncLifetime
{
    private const string Url = "/api/suppliers";
    private readonly SqliteDatabase _db = new();
    private ModuleTestHost _host = null!;

    public async ValueTask InitializeAsync() => _host = await ModuleTestHost.StartAsync(new SuppliersModule(), s => s
        .AddScoped<ISuppliersRepository>(_ => new SuppliersRepository(_db.Open()))
        .AddScoped<ISupplierRules>(_ => new SuppliersRepository(_db.Open())));

    public async ValueTask DisposeAsync()
    {
        await _host.DisposeAsync();
        _db.Dispose();
    }

    private int Add(string name, int creatorId = 1, int organizationId = 1) =>
        _db.Data.Add(new Supplier { Name = name, OrganizationId = organizationId }, creatorId).Id;

    private int AddOrder(int id) => _db.Data.AddOrder(
        _db.Data.AddFinanceSubDepartment(_db.Data.AddFinanceSource().Id).Id, o => o.SupplierId = id).Id;

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url = "", object? body = null,
        RoleName role = RoleName.Administrator, int userId = 1)
    {
        _host.User.Id = _db.User.Id = userId;
        return _host.SendAsync(role, method, Url + url, body);
    }

    private async Task<JsonElement> GetAsync(string url) =>
        await (await SendAsync(HttpMethod.Get, url)).Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private async Task<string> GetNamesAsync(string url) => string.Join(",",
        (await GetAsync(url)).GetProperty("collection").EnumerateArray().Select(i => i.GetProperty("name").GetString()));

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string property)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Contains(property, problem.GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }

    [Fact]
    public async Task List_is_searched_ordered_and_limited_to_the_organization()
    {
        Add("Beta");
        Add("Alpha");
        Add("Other", 4, 2);
        await SendAsync(HttpMethod.Delete, $"/{Add("Deleted")}");

        Assert.Equal("Beta,Alpha", await GetNamesAsync(""));
        Assert.Equal("Alpha,Beta", await GetNamesAsync("?order=Name"));
        Assert.Equal("Beta,Alpha", await GetNamesAsync("?order=Name&desc=true"));
        Assert.Equal("Alpha", await GetNamesAsync("?search=LPH"));
        Assert.Equal(2, (await GetAsync("?offset=1")).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(HttpMethod.Get, "?page=0")).StatusCode);
    }

    [Fact]
    public async Task Item_shows_its_last_editor()
    {
        var id = Add("Alpha", 2);
        Assert.Equal((2, "Last2 F.M.", 2), Read(await GetAsync($"/{id}")));

        await SendAsync(HttpMethod.Put, $"/{id}", new { id, name = "Beta" });

        Assert.Equal((1, "Last1 F.M.", 2), Read(await GetAsync($"/{id}")));
        Assert.Equal((1, "Last1 F.M.", 2), Read((await GetAsync("")).GetProperty("collection")[0]));

        static (int, string?, int) Read(JsonElement e) =>
            (e.GetProperty("editorId").GetInt32(), e.GetProperty("editor").GetString(), e.GetProperty("creatorId").GetInt32());
    }

    [Fact]
    public async Task Missing_and_foreign_items_are_not_found()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, "/99")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/{Add("Other", 4, 2)}")).StatusCode);
    }

    [Fact]
    public async Task Created_item_is_returned_and_belongs_to_the_user()
    {
        var response = await SendAsync(HttpMethod.Post, body: new { name = "Alpha", comment = "Fast", phone = "100" }, role: RoleName.User, userId: 2);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("id").GetInt32();
        var entity = _db.Data.Find<Supplier>(id)!;
        Assert.Equal(("Alpha", 1, 2), (entity.Name, entity.OrganizationId, entity.CreatorId));
        Assert.Equal(("Fast", "100"), (entity.Comment, entity.Phone));
    }

    [Fact]
    public async Task Name_is_required_limited_and_unique()
    {
        var id = Add("Alpha");
        var otherId = Add("Beta");
        Add("Other", 4, 2);
        var longest = new string('a', PersistenceConstant.FieldMedium);

        foreach (var name in new[] { null, "", longest + "a", "ALPHA" })
        {
            await AssertInvalidAsync(await SendAsync(HttpMethod.Post, body: new { name }), "Name");
            await AssertInvalidAsync(await SendAsync(HttpMethod.Put, $"/{otherId}", new { id = otherId, name }), "Name");
        }

        // its own name and a name of another organization are free
        Assert.Equal(HttpStatusCode.Accepted, (await SendAsync(HttpMethod.Put, $"/{id}", new { id, name = "ALPHA" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, body: new { name = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, body: new { name = longest })).StatusCode);
    }

    [Fact(Explicit = true), Trait("Bug", "BUG-015")]
    public async Task Wildcards_in_the_name_are_plain_text()
    {
        Add("Box");

        Assert.Equal(HttpStatusCode.Created, (await SendAsync(HttpMethod.Post, body: new { name = "B_x" })).StatusCode);
    }

    [Fact]
    public async Task Update_changes_the_item()
    {
        var id = Add("Alpha");

        var response = await SendAsync(HttpMethod.Put, $"/{id}", new { id, name = "Beta", comment = "Fast", phone = "100" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var entity = _db.Data.Find<Supplier>(id)!;
        Assert.Equal("Beta", entity.Name);
        Assert.Equal(("Fast", "100"), (entity.Comment, entity.Phone));
    }

    [Fact]
    public async Task Update_needs_an_existing_item_and_the_same_id()
    {
        var id = Add("Alpha");

        await AssertInvalidAsync(await SendAsync(HttpMethod.Put, "/99", new { id = 99, name = "Beta" }), "Id");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(HttpMethod.Put, "/99", new { id, name = "Beta" })).StatusCode);
        Assert.Equal("Alpha", _db.Data.Find<Supplier>(id)!.Name);
    }

    [Fact]
    public async Task Delete_hides_the_item()
    {
        var id = Add("Alpha");

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/{id}")).StatusCode);

        Assert.True(_db.Data.Find<Supplier>(id)!.Deleted);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/{id}")).StatusCode);
    }

    [Fact]
    public async Task Used_item_cannot_be_deleted()
    {
        var id = Add("Alpha");
        AddOrder(id);

        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(HttpMethod.Delete, $"/{id}")).StatusCode);
        Assert.False(_db.Data.Find<Supplier>(id)!.Deleted);
    }

    [Fact]
    public async Task User_changes_only_own_items()
    {
        var own = Add("Own", 2);
        var foreign = Add("Foreign");

        Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await PutAsync(own)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(own)).StatusCode);

        Task<HttpResponseMessage> PutAsync(int id) => SendAsync(HttpMethod.Put, $"/{id}", new { id, name = "New" }, RoleName.User, 2);
        Task<HttpResponseMessage> DeleteAsync(int id) => SendAsync(HttpMethod.Delete, $"/{id}", null, RoleName.User, 2);
    }

    [Fact]
    public async Task Merge_moves_the_orders_and_deletes_the_sources()
    {
        var (target, source, unrelated, foreign) = (Add("Target"), Add("Source"), Add("Unrelated"), Add("Other", 4, 2));
        var orderId = AddOrder(source);

        var response = await SendAsync(HttpMethod.Post, "/merge", new { targetId = target, sourceIds = new[] { source, foreign } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(target, _db.Data.Find<Promasy.Domain.Orders.Order>(orderId)!.SupplierId);
        Assert.Equal([false, true, false, false],
            new[] { target, source, unrelated, foreign }.Select(i => _db.Data.Find<Supplier>(i)!.Deleted));
    }

    [Fact]
    public async Task Merge_is_validated()
    {
        var id = Add("Target");

        await AssertInvalidAsync(await MergeAsync(id), "SourceIds");
        await AssertInvalidAsync(await MergeAsync(id, id), "TargetId");
        await AssertInvalidAsync(await MergeAsync(99, id), "TargetId");

        Task<HttpResponseMessage> MergeAsync(int targetId, params int[] sourceIds) =>
            SendAsync(HttpMethod.Post, "/merge", new { targetId, sourceIds });
    }

    [Fact]
    public async Task Merge_without_sources_is_a_bad_request()
    {
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, "/merge", new { targetId = Add("Target") }), "SourceIds");
    }

    [Theory]
    [InlineData(RoleName.Administrator)]
    [InlineData(RoleName.Director)]
    [InlineData(RoleName.HeadOfDepartment)]
    [InlineData(RoleName.User)]
    public void Permissions_depend_on_the_role(RoleName role)
    {
        var condition = role == RoleName.User ? PermissionCondition.SameUser : PermissionCondition.Allowed;
        var expected = new Dictionary<(string, PermissionAction), PermissionCondition>
        {
            [("Supplier", PermissionAction.Create)] = PermissionCondition.Allowed,
            [("Supplier", PermissionAction.Update)] = condition,
            [("Supplier", PermissionAction.Delete)] = condition
        };
        if (role == RoleName.Administrator)
        {
            expected[("Supplier", PermissionAction.Merge)] = PermissionCondition.Allowed;
        }

        Assert.Equal(expected.OrderBy(p => p.Key.Item2), _host.GetPermissions(role).OrderBy(p => p.Key.Action));
    }

    [Fact]
    public async Task Access_is_restricted()
    {
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(HttpMethod.Post, "/merge", new { targetId = 1, sourceIds = new[] { 2 } }, RoleName.Director)).StatusCode);

        _host.User.Authenticated = false;
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Post, body: new { name = "Alpha" })).StatusCode);
    }

    /// <summary>
    /// No role uses these conditions now, but the rules must be ready for them.
    /// </summary>
    [Fact]
    public async Task Rules_know_where_the_creator_works()
    {
        var id = Add("Alpha", 3);
        var rules = new SuppliersRepository(_db.Open());
        var ct = TestContext.Current.CancellationToken;

        Assert.True(await rules.IsSameOrganizationAsync(id, 1, ct));
        Assert.False(await rules.IsSameOrganizationAsync(id, 2, ct));
        Assert.True(await rules.IsSameDepartmentAsync(id, 2, ct));
        Assert.False(await rules.IsSameDepartmentAsync(id, 1, ct));
        Assert.True(await rules.IsSameSubDepartmentAsync(id, 3, ct));
        Assert.False(await rules.IsSameSubDepartmentAsync(id, 1, ct));
    }

    [Fact]
    public async Task Comment_and_phone_are_searched_and_limited()
    {
        _db.Data.Add(new Supplier { Name = "Alpha", Comment = "Fast delivery", Phone = "+380441", OrganizationId = 1 });
        Add("Beta");

        Assert.Equal("Alpha", await GetNamesAsync("?search=DELIVERY"));
        Assert.Equal("Alpha", await GetNamesAsync("?search=8044"));
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, body: new
            { name = "New", comment = new string('a', PersistenceConstant.FieldLarge + 1) }), "Comment");
        await AssertInvalidAsync(await SendAsync(HttpMethod.Post, body: new
            { name = "New", phone = new string('1', PersistenceConstant.FieldMedium + 1) }), "Phone");
    }
}
