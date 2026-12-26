using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Persistence.Context;
using Promasy.Persistence.Seed;

namespace Promasy.Persistence
{
    public static class DependencyInjection
    {
        /// <summary>
        /// Registers the database and its triggers.
        /// </summary>
        public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<PromasyContext>(o =>
            {
                o.UseNpgsql(configuration.GetConnectionString("DatabaseConnection"));
                // The overload without arguments uses Assembly.GetCallingAssembly(), which returns another assembly
                // once the JIT optimizes this lambda, and then no trigger is registered.
                o.UseTriggers(c => c.AddAssemblyTriggers(typeof(DependencyInjection).Assembly));
            });
            services.AddScoped<IDatabase, PromasyDatabase>();

            return services;
        }

        /// <summary>
        /// Applies migrations, then creates the missing roles and the default organization in one transaction.
        /// </summary>
        public static IApplicationBuilder PreparePersistence(this IApplicationBuilder app)
        {
            using var serviceScope = app.ApplicationServices
                .GetRequiredService<IServiceScopeFactory>()
                .CreateScope();

            using var context = serviceScope.ServiceProvider.GetRequiredService<PromasyContext>();
            context.Database.Migrate();

            using var trx = context.Database.BeginTransaction();
            try
            {
                RoleSeed.EnsureRolesCreated(context);

                var seedingSettings = serviceScope.ServiceProvider.GetRequiredService<IConfiguration>()
                    .GetSection("DefaultOrganizationSeed")
                    .Get<DefaultOrganizationSeedSettings>();

                OrganizationSeed.EnsureDefaultsCreated(context, seedingSettings);

                trx.Commit();
                
                return app;
            }
            catch (Exception)
            {
                trx.Rollback();
                throw;
            }
        }
    }
}