using Microsoft.EntityFrameworkCore;
using Promasy.Domain.Manufacturers;
using Promasy.Domain.Orders;
using Promasy.Tests.Common.Database;

namespace Promasy.Persistence.UnitTests;

public class TriggerTests : IDisposable
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly SqliteDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Insert_sets_the_creator_the_date_and_the_organization_of_the_user()
    {
        _db.User.Id = 2;
        var before = DateTime.UtcNow;
        var database = _db.Open();
        var unit = new Unit { Name = "Box", CreatorId = 99 };

        database.Units.Add(unit);
        await database.SaveChangesAsync(Ct);

        Assert.Equal(2, unit.CreatorId);
        Assert.Equal(1, unit.OrganizationId);
        Assert.InRange(unit.CreatedDate, before, DateTime.UtcNow);
        Assert.Null(unit.ModifierId);
        Assert.Null(unit.ModifiedDate);
    }

    [Fact]
    public async Task Insert_keeps_an_explicit_organization()
    {
        var database = _db.Open();
        var unit = new Unit { Name = "Box", OrganizationId = 2 };

        database.Units.Add(unit);
        await database.SaveChangesAsync(Ct);

        Assert.Equal(2, unit.OrganizationId);
    }

    [Fact]
    public async Task Insert_without_a_user_keeps_the_given_creator()
    {
        _db.User.Authenticated = false;
        var database = _db.Open();
        var unit = new Unit { Name = "Box", CreatorId = 3, OrganizationId = 1 };

        database.Units.Add(unit);
        await database.SaveChangesAsync(Ct);

        Assert.Equal(3, unit.CreatorId);
    }

    [Fact]
    public async Task Update_sets_only_the_modifier_and_keeps_the_organization()
    {
        var id = _db.Data.AddUnit(creatorId: 3).Id;
        _db.User.Id = 2;
        var database = _db.Open();

        (await database.Units.SingleAsync(Ct)).Name = "Box";
        await database.SaveChangesAsync(Ct);

        var unit = _db.Data.Find<Unit>(id)!;
        Assert.Equal(("Box", 3, 2, 1), (unit.Name, unit.CreatorId, unit.ModifierId, unit.OrganizationId));
        Assert.NotNull(unit.ModifiedDate);
    }

    [Fact]
    public async Task Update_without_a_user_keeps_the_last_modifier()
    {
        var id = _db.Data.Add(new Unit { Name = "Piece", OrganizationId = 1, ModifierId = 3 }).Id;
        _db.User.Authenticated = false;
        var database = _db.Open();

        (await database.Units.SingleAsync(Ct)).Name = "Box";
        await database.SaveChangesAsync(Ct);

        Assert.Equal(3, _db.Data.Find<Unit>(id)!.ModifierId);
    }

    [Fact]
    public async Task Delete_marks_the_entity_as_deleted_by_the_user()
    {
        var id = _db.Data.AddUnit().Id;
        _db.User.Id = 2;
        var database = _db.Open();

        database.Units.Remove(await database.Units.SingleAsync(Ct));
        await database.SaveChangesAsync(Ct);

        var unit = _db.Data.Find<Unit>(id);
        Assert.NotNull(unit);
        Assert.True(unit.Deleted);
        Assert.Equal(2, unit.ModifierId);
        Assert.Empty(await _db.Open().Units.ToListAsync(Ct));
    }

    [Fact]
    public async Task Several_entities_are_saved_together()
    {
        var database = _db.Open();
        database.Units.AddRange(new Unit { Name = "A" }, new Unit { Name = "B" });
        database.Manufacturers.Add(new Manufacturer { Name = "C" });

        await database.SaveChangesAsync(Ct);

        Assert.Equal([1, 1], await _db.Open().Units.Select(u => u.OrganizationId).ToListAsync(Ct));
        Assert.Equal(1, await _db.Open().Manufacturers.Select(u => u.CreatorId).SingleAsync(Ct));
    }
}
