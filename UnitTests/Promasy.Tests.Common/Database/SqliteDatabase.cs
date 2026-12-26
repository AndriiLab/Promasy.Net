using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Persistence.Context;

namespace Promasy.Tests.Common.Database;

/// <summary>
/// The production context, database and triggers over an in-memory SQLite database.
/// <para>
/// Not covered here, it needs PostgreSQL: full-text search, waiting on advisory locks, the SQL of the views,
/// functions and migrations. The views and functions below are replacements with the same meaning.
/// </para>
/// </summary>
public sealed class SqliteDatabase : IDisposable
{
    /// <summary>Seeding takes most of the time, so it is done once and every test gets its own copy.</summary>
    private static readonly Lazy<SqliteDatabase> Template = new(() =>
    {
        var template = new SqliteDatabase(false);
        template.Data.Seed();
        return template;
    });

    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly List<IServiceScope> _scopes = [];

    public FakeUserContext User { get; }

    /// <summary>Default data, see <see cref="TestData"/></summary>
    public TestData Data { get; }

    public SqliteDatabase(bool seed = true)
    {
        User = new FakeUserContext();
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        RegisterFunctions();

        var services = new ServiceCollection();
        services.AddSingleton<IUserContext>(User);
        services.AddDbContext<PromasyContext>(o =>
        {
            o.UseSqlite(_connection);
            o.ReplaceService<IModelCustomizer, SqliteModelCustomizer>();
            ((IDbContextOptionsBuilderInfrastructure)o).AddOrUpdateExtension(new ILikeOptionsExtension());
            o.UseTriggers(c => c.AddAssemblyTriggers(typeof(PromasyContext).Assembly));
        });
        services.AddScoped<IDatabase, PromasyDatabase>();
        _provider = services.BuildServiceProvider();

        Data = new TestData(this);
        if (seed)
        {
            CopyFrom(Template.Value);
            return;
        }

        using var scope = _provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PromasyContext>();
        context.Database.EnsureCreated();
        context.Database.ExecuteSqlRaw(ViewsSql);
    }

    private void CopyFrom(SqliteDatabase template)
    {
        lock (template)
        {
            template._connection.BackupDatabase(_connection);
        }

        Data.ContinueAfter(template.Data);
    }

    /// <summary>
    /// New context, as in a new request: nothing is tracked and the organization filter uses the current <see cref="User"/>.
    /// </summary>
    public IDatabase Open() => OpenScope().GetRequiredService<IDatabase>();

    /// <inheritdoc cref="Open"/>
    public PromasyContext OpenContext() => OpenScope().GetRequiredService<PromasyContext>();

    public void Dispose()
    {
        _scopes.ForEach(s => s.Dispose());
        _provider.Dispose();
        _connection.Dispose();
    }

    private IServiceProvider OpenScope()
    {
        var scope = _provider.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider;
    }

    private void RegisterFunctions()
    {
        _connection.CreateFunction<string?, string?, string?, bool?>(ILikeTranslator.FunctionName, ILike, isDeterministic: true);
        _connection.CreateFunction<int, int, int>("pg_advisory_xact_lock", (_, _) => 0);
        _connection.CreateFunction<int?, string?>("FN_GetEmployeeShortName", id =>
        {
            using var command = _connection.CreateCommand();
            command.CommandText = """SELECT "ShortName" FROM "Employees" WHERE "Id" = $id""";
            command.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
            return command.ExecuteScalar() as string;
        });
    }

    private static bool? ILike(string? value, string? pattern, string? escape)
    {
        if (value is null || pattern is null || escape is null)
        {
            return null;
        }

        // an empty escape means that no character is special except the wildcards
        var escaped = escape.Length == 0 ? "" : $"{Regex.Escape(escape)}(.)|";
        var regex = Regex.Replace(pattern, $"{escaped}.", m => m.Value switch
        {
            "%" => ".*",
            "_" => ".",
            _ => Regex.Escape(m.Groups[1].Success ? m.Groups[1].Value : m.Value)
        }, RegexOptions.Singleline);
        return Regex.IsMatch(value, $@"\A{regex}\z", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    }

    private static string Spent(string source, int type) =>
        $"""COALESCE((SELECT SUM(O."Total") FROM "Orders" O JOIN "FinanceSubDepartments" D ON D."Id" = O."FinanceSubDepartmentId" WHERE {source} AND D."Deleted" = 0 AND O."Deleted" = 0 AND O."Type" = {type}), 0)""";

    private static string Assigned(string column) =>
        $"""COALESCE((SELECT SUM(D."{column}") FROM "FinanceSubDepartments" D WHERE D."FinanceSourceId" = F."Id" AND D."Deleted" = 0), 0)""";

    private static readonly string ViewsSql =
        $"""
         CREATE VIEW "VW_FinanceSources" AS SELECT F.*,
             F."TotalMaterials" - {Assigned("TotalMaterials")} AS "UnassignedMaterials",
             F."TotalEquipment" - {Assigned("TotalEquipment")} AS "UnassignedEquipment",
             F."TotalServices" - {Assigned("TotalServices")} AS "UnassignedServices",
             F."TotalMaterials" - {Spent("D.\"FinanceSourceId\" = F.\"Id\"", 1)} AS "LeftMaterials",
             F."TotalEquipment" - {Spent("D.\"FinanceSourceId\" = F.\"Id\"", 2)} AS "LeftEquipment",
             F."TotalServices" - {Spent("D.\"FinanceSourceId\" = F.\"Id\"", 3)} AS "LeftServices"
         FROM "FinanceSources" F;
         CREATE VIEW "VW_FinanceSubDepartments" AS SELECT F.*,
             F."TotalMaterials" - {Spent("D.\"Id\" = F.\"Id\"", 1)} AS "LeftMaterials",
             F."TotalEquipment" - {Spent("D.\"Id\" = F.\"Id\"", 2)} AS "LeftEquipment",
             F."TotalServices" - {Spent("D.\"Id\" = F.\"Id\"", 3)} AS "LeftServices"
         FROM "FinanceSubDepartments" F;
         """;
}
