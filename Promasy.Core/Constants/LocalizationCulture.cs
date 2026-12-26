namespace Promasy.Core.Constants;

/// <summary>
/// Cultures which the API can respond in. English is the default one.
/// </summary>
public static class LocalizationCulture
{
    public const string EnglishUs = "en-US";
    public const string Ukrainian = "uk-UA";

    public static readonly string[] SupportedCultures = { EnglishUs, Ukrainian };
}