using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Promasy.Modules.Core.Modules;

/// <summary>
/// Part of a module with endpoints under the route of its parent. The parent registers and maps it.
/// </summary>
public abstract class SubModule : IModule
{
    public abstract string Tag { get; }
    public string RoutePrefix { get; }

    public SubModule(string parentRoutePrefix, string submodulePrefix)
    {
        RoutePrefix = $"{parentRoutePrefix}{submodulePrefix}";
    }
    public abstract IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration);

    public abstract WebApplication MapEndpoints(WebApplication app);
}