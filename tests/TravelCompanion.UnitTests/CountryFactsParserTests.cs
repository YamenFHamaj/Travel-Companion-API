using System.Text.Json;
using TravelCompanion.Infrastructure.ReferenceData;

namespace TravelCompanion.UnitTests;

public sealed class CountryFactsParserTests
{
    private const string Sample = """
    [
      {"cca2":"BB","languages":{"eng":"English"},"idd":{"root":"+1","suffixes":["246"]}},
      {"cca2":"US","languages":{"eng":"English"},"idd":{"root":"+1","suffixes":["201","202"]}},
      {"cca2":"CH","languages":{"fra":"French","gsw":"Swiss German"},"idd":{"root":"+4","suffixes":["1"]}},
      {"cca2":"AQ","languages":{},"idd":{"root":"","suffixes":[]}},
      {"cca2":"XYZ","languages":{"eng":"English"}}
    ]
    """;

    [Fact]
    public void ParsesLanguagesAndCallingCodes()
    {
        using var document = JsonDocument.Parse(Sample);
        var facts = CountryFactsParser.Parse(document.RootElement).ToDictionary(item => item.CountryCode);

        Assert.Equal(["BB", "US", "CH"], facts.Keys);
        Assert.Equal(["English"], facts["BB"].LanguageNames);
        Assert.Equal(["en"], facts["BB"].LanguageCodes);
        Assert.Equal("+1246", facts["BB"].CallingCode);
        Assert.Equal("+1", facts["US"].CallingCode);
        Assert.Equal("+41", facts["CH"].CallingCode);
        Assert.Equal(["fr", "gsw"], facts["CH"].LanguageCodes);
    }

    [Fact]
    public void RejectsNonArrayPayload()
    {
        using var document = JsonDocument.Parse("""{"records":[]}""");
        Assert.Throws<InvalidOperationException>(() => CountryFactsParser.Parse(document.RootElement));
    }
}
