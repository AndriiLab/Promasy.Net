using Promasy.Application.Helpers;
using Promasy.Domain.Orders;
using Promasy.Tests.Common.Database;

namespace Promasy.Application.UnitTests;

/// <summary>
/// Employees 1 and 2 work in department 1 (sub-departments 1 and 2), employee 3 in department 2 (sub-department 3).
/// </summary>
public class PermissionRulesRepositoryHelperTests : IDisposable
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task Organization_is_compared_with_the_entity(int organizationId, bool expected)
    {
        var id = AddUnit(1);

        Assert.Equal(expected, await PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Unit>(_db.Open(), id, organizationId, Ct));
    }

    [Theory]
    [InlineData(2, null, 1, true)]
    [InlineData(2, null, 2, false)]
    [InlineData(3, 1, 1, true)]
    [InlineData(3, 1, 2, true)]
    [InlineData(3, null, 1, false)]
    public async Task Department_is_the_one_of_the_creator_or_the_modifier(int creatorId, int? modifierId, int departmentId, bool expected)
    {
        var id = AddUnit(creatorId, modifierId);

        Assert.Equal(expected, await PermissionRulesRepositoryHelper.IsSameDepartmentAsync<Unit>(_db.Open(), id, departmentId, Ct));
    }

    [Theory]
    [InlineData(2, null, 2, true)]
    [InlineData(2, null, 1, false)]
    [InlineData(2, 1, 1, true)]
    [InlineData(2, 1, 3, false)]
    public async Task Sub_department_is_the_one_of_the_creator_or_the_modifier(int creatorId, int? modifierId, int subDepartmentId, bool expected)
    {
        var id = AddUnit(creatorId, modifierId);

        Assert.Equal(expected, await PermissionRulesRepositoryHelper.IsSameSubDepartmentAsync<Unit>(_db.Open(), id, subDepartmentId, Ct));
    }

    [Theory]
    [InlineData(2, null, 2, true)]
    [InlineData(2, 3, 2, true)]
    [InlineData(2, 3, 3, true)]
    [InlineData(2, 3, 1, false)]
    [InlineData(2, null, 1, false)]
    public async Task User_is_the_creator_or_the_modifier(int creatorId, int? modifierId, int userId, bool expected)
    {
        var id = AddUnit(creatorId, modifierId);

        Assert.Equal(expected, await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(_db.Open(), id, userId, Ct));
        Assert.Equal(expected, await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(_db.Open(), [id], userId, Ct));
    }

    [Fact]
    public async Task Unknown_id_matches_nobody()
    {
        var database = _db.Open();

        Assert.False(await PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Unit>(database, 99, 1, Ct));
        Assert.False(await PermissionRulesRepositoryHelper.IsSameDepartmentAsync<Unit>(database, 99, 1, Ct));
        Assert.False(await PermissionRulesRepositoryHelper.IsSameSubDepartmentAsync<Unit>(database, 99, 1, Ct));
        Assert.False(await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(database, 99, 1, Ct));
    }

    [Fact]
    public async Task Several_ids_must_all_match()
    {
        int[] own = [AddUnit(2), AddUnit(3, 2)];
        int[] mixed = [.. own, AddUnit(3)];

        Assert.True(await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(_db.Open(), own, 2, Ct));
        Assert.False(await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(_db.Open(), mixed, 2, Ct));
        Assert.True(await PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Unit>(_db.Open(), mixed, 1, Ct));
        Assert.False(await PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Unit>(_db.Open(), mixed, 2, Ct));
    }

    /// <summary>
    /// The callers must check that the list is not empty and that the entities exist.
    /// </summary>
    [Fact]
    public async Task Empty_list_and_unknown_ids_pass_the_bulk_checks()
    {
        Assert.True(await PermissionRulesRepositoryHelper.IsSameUserAsync<Unit>(_db.Open(), [], 2, Ct));
        Assert.True(await PermissionRulesRepositoryHelper.IsSameOrganizationAsync<Unit>(_db.Open(), [99], 2, Ct));
    }

    private int AddUnit(int creatorId, int? modifierId = null) =>
        _db.Data.Add(new Unit { Name = "Unit", OrganizationId = 1, ModifierId = modifierId }, creatorId).Id;
}
