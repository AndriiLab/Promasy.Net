using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;
using Promasy.Persistence.Context;
using Promasy.Tests.Common;

namespace Promasy.Persistence.UnitTests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddPersistence_registers_the_database_with_the_configured_connection()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DatabaseConnection"] = "Host=test-host;Database=test"
        }).Build();
        using var provider = new ServiceCollection()
            .AddSingleton<IUserContext>(new FakeUserContext())
            .AddPersistence(configuration)
            .BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.IsType<PromasyDatabase>(scope.ServiceProvider.GetRequiredService<IDatabase>());
        var context = scope.ServiceProvider.GetRequiredService<PromasyContext>();
        Assert.Contains("test-host", context.Database.GetConnectionString());
    }

    [Fact]
    public void Design_time_factory_requires_the_environment_name()
    {
        Assert.SkipWhen(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") is not null, "The variable is set");

        Assert.Throws<ArgumentNullException>(() => new PromasyContextFactory().CreateDbContext([]));
    }
}
