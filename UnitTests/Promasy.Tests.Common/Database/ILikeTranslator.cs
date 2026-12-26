using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.Extensions.DependencyInjection;

namespace Promasy.Tests.Common.Database;

/// <summary>
/// Translates <c>EF.Functions.ILike(value, pattern[, escape])</c> to the function <see cref="SqliteDatabase"/> registers for it.
/// As in Npgsql, there is no escape character unless it is passed: the short form is sent as <c>ILIKE pattern ESCAPE ''</c>.
/// </summary>
internal class ILikeTranslator(ISqlExpressionFactory sql) : IMethodCallTranslatorPlugin, IMethodCallTranslator
{
    public const string FunctionName = "pg_ilike";

    public IEnumerable<IMethodCallTranslator> Translators => [this];

    public SqlExpression? Translate(SqlExpression? instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        return method.DeclaringType == typeof(NpgsqlDbFunctionsExtensions) && method.Name == "ILike"
            ? sql.Function(FunctionName, [arguments[1], arguments[2], arguments.Count == 4 ? arguments[3] : sql.Constant("")],
                nullable: true, [true, true, true], typeof(bool))
            : null;
    }
}

internal class ILikeOptionsExtension : IDbContextOptionsExtension
{
    public DbContextOptionsExtensionInfo Info => new ExtensionInfo(this);

    public void ApplyServices(IServiceCollection services) =>
        services.AddScoped<IMethodCallTranslatorPlugin, ILikeTranslator>();

    public void Validate(IDbContextOptions options)
    {
    }

    private class ExtensionInfo(IDbContextOptionsExtension extension) : DbContextOptionsExtensionInfo(extension)
    {
        public override bool IsDatabaseProvider => false;
        public override string LogFragment => "ILike ";
        public override int GetServiceProviderHashCode() => 0;
        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;
        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
        }
    }
}
