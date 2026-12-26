using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Promasy.Domain.Employees;
using Promasy.Domain.Orders;

namespace Promasy.Tests.Common.Database;

/// <summary>
/// Replaces the parts of the production model which only PostgreSQL understands.
/// </summary>
internal class SqliteModelCustomizer(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);

        modelBuilder.HasDefaultSchema(null);
        foreach (var function in modelBuilder.Model.GetDbFunctions().Cast<IMutableDbFunction>())
        {
            function.Schema = null;
        }

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetDeclaredProperties()))
        {
            if (property.GetDefaultValueSql() == "now()")
            {
                property.SetDefaultValueSql("CURRENT_TIMESTAMP");
            }
        }

        modelBuilder.Entity<Employee>().Property(e => e.ShortName).HasComputedColumnSql(
            """
            "LastName" || ' ' || substr("FirstName", 1, 1) || '.' ||
            CASE WHEN "MiddleName" IS NULL THEN '' ELSE substr("MiddleName", 1, 1) || '.' END
            """, stored: true);
        modelBuilder.Entity<Order>().Property(o => o.Total).HasComputedColumnSql(
            """CASE WHEN "Deleted" = 0 AND "OnePrice" * "Amount" > 0 THEN "OnePrice" * "Amount" ELSE 0 END""", stored: true);
    }
}
