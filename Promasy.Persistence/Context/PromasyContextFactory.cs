using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Promasy.Persistence.Context
{
    /// <summary>
    /// Creates the context for the EF Core tools. It reads the settings of Promasy.Web.Api, so the tools must run in the
    /// directory of this project with <c>ASPNETCORE_ENVIRONMENT</c> set.
    /// </summary>
    public class PromasyContextFactory : IDesignTimeDbContextFactory<PromasyContext>
    {
        private const string ConnectionStringName = "DatabaseConnection";
        private const string AspNetCoreEnvironment = "ASPNETCORE_ENVIRONMENT";

        public PromasyContext CreateDbContext(string[] args)
        {
            var basePath = Path.Combine(Directory.GetCurrentDirectory(), "..", "Promasy.Web.Api");
            var envName = Environment.GetEnvironmentVariable(AspNetCoreEnvironment);
            ArgumentException.ThrowIfNullOrEmpty(envName);
            return Create(basePath, envName);
        }

        public static PromasyContext CreateNewInstance(DbContextOptions<PromasyContext> options) =>
            new(options, null);

        private static PromasyContext Create(string basePath, string environmentName)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(basePath)
                .AddJsonFile("appsettings.json")
                .AddJsonFile("appsettings.Local.json", optional: true)
                .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            var connectionString = configuration.GetConnectionString(ConnectionStringName);

            if (string.IsNullOrEmpty(connectionString))
            {
                throw new ArgumentException($"Connection string '{ConnectionStringName}' is null or empty.",
                    nameof(connectionString));
            }

            Console.WriteLine($"PromasyContextFactory.Create(string): Connection string: '{connectionString}'.");

            var optionsBuilder = new DbContextOptionsBuilder<PromasyContext>();

            optionsBuilder.UseNpgsql(connectionString);

            return CreateNewInstance(optionsBuilder.Options);
        }
    }
}