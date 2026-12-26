using Microsoft.Extensions.Localization;

namespace Promasy.Tests.Common;

/// <summary>
/// Returns the resource key as the text, so tests do not depend on translations.
/// </summary>
public class KeyLocalizer<T> : IStringLocalizer<T>
{
    public LocalizedString this[string name] => new(name, name);

    public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(name, arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
