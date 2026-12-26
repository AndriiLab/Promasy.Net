
namespace Promasy.Core.Extensions;

public static class StringExtensions
{
    /// <summary>
    /// Converts the name to camel case, as in JSON responses, and removes spaces.
    /// </summary>
    public static string ToCamelCase(this string name)
    {
        return System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(name).Replace(" ", string.Empty);
    }
}