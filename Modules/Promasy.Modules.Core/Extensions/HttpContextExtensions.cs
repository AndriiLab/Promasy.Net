using Microsoft.AspNetCore.Http;

namespace Promasy.Modules.Core.Extensions;

public static class HttpContextExtensions
{
    /// <summary>
    /// Address of the client. Behind a trusted proxy it is set by the forwarded headers middleware,
    /// the X-Forwarded-For header must not be read directly because anyone can send it.
    /// </summary>
    public static string? GetIpAddress(this HttpContext ctx)
    {
        var ip = ctx.Connection.RemoteIpAddress;
        return ip is { IsIPv4MappedToIPv6: true }
            ? ip.MapToIPv4().ToString()
            : ip?.ToString();
    }
}