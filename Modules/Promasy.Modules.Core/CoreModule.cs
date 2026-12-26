using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promasy.Modules.Core.Modules;
using Promasy.Modules.Core.Permissions;
using Promasy.Modules.Core.Serialization;
using Promasy.Modules.Core.Settings;

namespace Promasy.Modules.Core;

/// <summary>
/// Services shared by the other modules. It has no endpoints and must be registered first.
/// </summary>
public class CoreModule : IModule
{
    public string Tag { get; } = "";
    public string RoutePrefix { get; } = "";

    public IServiceCollection RegisterServices(IServiceCollection builder, IConfiguration configuration)
    {
        builder.Configure<JsonOptions>(o => o.SerializerOptions.Converters.Add(new DateOnlyConverter()));
        builder.AddSingleton<IPermissionsServiceBuilder, PermissionsServiceBuilder>();
        builder.AddSingleton<IPermissionsService>(s => s.GetRequiredService<IPermissionsServiceBuilder>().Build());
        var config = configuration.GetSection("CoreModule").Get<CoreModuleSettings>();
        QuestPDF.Settings.License = config.QuestPdfLicenseType;
        // QuestPDF 2026.9 stopped using system fonts and fails on missing ones by default; reports use Arial
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;

        return builder;
    }

    public WebApplication MapEndpoints(WebApplication app)
    {
        return app;
    }
}