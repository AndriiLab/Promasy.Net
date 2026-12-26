using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Promasy.Modules.Core.Modules;

/// <summary>
/// Feature with its own services and endpoints.
/// </summary>
public interface IModule
{
    /// <summary>
    /// Name of the feature in permissions and in the API description.
    /// </summary>
    string Tag { get; }
    /// <summary>
    /// Common beginning of the routes of the module.
    /// </summary>
    string RoutePrefix { get; }
    /// <summary>
    /// Registers the services which are not found by convention, see <see cref="ModuleExtensions.RegisterModule{TModule}"/>.
    /// </summary>
    IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration);
    /// <summary>
    /// Maps the endpoints and registers their permissions.
    /// </summary>
    WebApplication MapEndpoints(WebApplication app);
}