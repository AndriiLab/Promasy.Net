using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Application.Interfaces;

namespace Promasy.Modules.Core.Modules;

public static class ModuleExtensions
{
    private static readonly List<IModule> RegisteredModules = [];

    /// <summary>
    /// Registers the module and, from its assembly, all validators and the implementations of <see cref="IService"/>,
    /// </summary>
    /// <see cref="IRepository"/> and <see cref="IRules{T}"/>, also internal ones.
    public static IServiceCollection RegisterModule<TModule>(this IServiceCollection services, IConfiguration configuration) where TModule : class, IModule
    {
        // register assembly validators
        services.AddValidatorsFromAssembly(typeof(TModule).Assembly, includeInternalTypes: true);

        // register module services decorated with IService and repositories decorated with IRepository
        // and rules decorated with IRules
        services.Scan(scan => scan
            .FromAssemblyOf<TModule>()
            .AddClasses(classes => classes.AssignableTo<IService>(), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime()
            .AddClasses(classes => classes.AssignableTo<IRepository>(), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime()
            .AddClasses(classes => classes.AssignableTo(typeof(IRules<>)), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());
        
        // register additional module services
        var module = Activator.CreateInstance<TModule>();
        module.RegisterServices(services, configuration);
        
        RegisteredModules.Add(module);

        return services;
    }

    /// <summary>
    /// Maps the endpoints of all registered modules in the order of their registration.
    /// </summary>
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        foreach (var module in RegisteredModules)
        {
            module.MapEndpoints(app);
        }
        return app;
    }
}