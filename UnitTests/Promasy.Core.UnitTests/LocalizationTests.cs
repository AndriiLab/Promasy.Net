using System.Globalization;
using System.Resources;
using Promasy.Core.Constants;
using Promasy.Core.Resources;

namespace Promasy.Core.UnitTests;

public class LocalizationTests
{
    [Fact]
    public void Supported_cultures_are_valid_and_start_with_the_default_one()
    {
        Assert.Equal(["en-US", "uk-UA"], LocalizationCulture.SupportedCultures);
        Assert.All(LocalizationCulture.SupportedCultures, c => Assert.Equal(c, CultureInfo.GetCultureInfo(c).Name));
    }

    [Fact]
    public void Shared_resource_has_no_empty_ukrainian_texts()
    {
        var assembly = typeof(SharedResource).Assembly.GetSatelliteAssembly(CultureInfo.GetCultureInfo("uk"));
        var name = Assert.Single(assembly.GetManifestResourceNames(), n => n.Contains("SharedResource"));
        using var reader = new ResourceReader(assembly.GetManifestResourceStream(name)!);

        var texts = reader.Cast<System.Collections.DictionaryEntry>().ToList();

        Assert.NotEmpty(texts);
        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace((string?)t.Value), $"'{t.Key}' is empty"));
    }
}
