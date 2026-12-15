using System.Globalization;
using System.Text.Json;
using TravelCompanion.Application.Places;
using TravelCompanion.Domain.Places;
using TravelCompanion.Infrastructure.Places;

namespace TravelCompanion.UnitTests;

public sealed class PlaceCatalogTests
{
    private const string NearbyResult = """
        {"results":{"bindings":[
          {"item":{"value":"http://www.wikidata.org/entity/Q1865249"},"coord":{"value":"Point(44.5212 40.1923)"},"sitelinks":{"value":"48"},"types":{"value":"Q1865249X,Q33506"},"labelEn":{"value":"Matenadaran"},"labelAr":{"value":"متحف ماتناداران"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q1865249"},"coord":{"value":"Point(44.6 40.3)"},"sitelinks":{"value":"48"},"types":{"value":"Q33506"},"labelEn":{"value":"Matenadaran duplicate"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q500"},"coord":{"value":"Point(44.51 40.18)"},"sitelinks":{"value":"7"},"types":{"value":"Q22698"},"labelMul":{"value":"Multilingual park"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q501"},"coord":{"value":"Point(44.51 40.18)"},"sitelinks":{"value":"9"},"types":{"value":"Q22698"}},
          {"item":{"value":"http://www.wikidata.org/entity/Q502"},"coord":{"value":"Point(200 40.18)"},"sitelinks":{"value":"9"},"types":{"value":"Q22698"},"labelEn":{"value":"Bad coordinates"}}
        ]}}
        """;

    [Fact]
    public void ParsesNearbyItemsAndSkipsDuplicatesUnnamedAndInvalidRows()
    {
        using var document = JsonDocument.Parse(NearbyResult);
        var items = WikidataPlaceParser.ParseItems(document.RootElement);

        Assert.Equal(["Q1865249", "Q500"], items.Select(item => item.Id));
        var museum = items[0];
        Assert.Equal("Matenadaran", museum.EnglishName);
        Assert.Equal("متحف ماتناداران", museum.ArabicName);
        Assert.Equal(40.1923m, museum.Latitude);
        Assert.Equal(44.5212m, museum.Longitude);
        Assert.Equal(48, museum.Sitelinks);
        Assert.Equal(["Q33506"], museum.TypeIds);
        Assert.Equal("Multilingual park", items[1].EnglishName);
    }

    [Fact]
    public void ParsesTypeClasses()
    {
        using var document = JsonDocument.Parse("""{"results":{"bindings":[{"t":{"value":"http://www.wikidata.org/entity/Q2977"},"classes":{"value":"Q16970,Q44539"}}]}}""");
        var classes = WikidataPlaceParser.ParseTypeClasses(document.RootElement);
        Assert.Equal(["Q16970", "Q44539"], classes["Q2977"]);
    }

    [Theory]
    [InlineData("Q16970,Q570116", PlaceCategory.Religious)]
    [InlineData("Q22698,Q43501", PlaceCategory.Family)]
    [InlineData("Q174782", PlaceCategory.Square)]
    [InlineData("Q33506,Q839954", PlaceCategory.Museum)]
    public void ClassifiesByPriority(string classIds, PlaceCategory expected) =>
        Assert.Equal(expected, WikidataPlaceParser.Classify(classIds.Split(',')));

    [Fact]
    public void IgnoresPlacesTravellersDoNotVisit() =>
        Assert.Null(WikidataPlaceParser.Classify(["Q1154710", "Q5"]));

    [Fact]
    public void IgnoresWholeCitiesEvenWhenTheyAreAlsoHistoricSites() =>
        Assert.Null(WikidataPlaceParser.Classify(["Q839954", "Q486972"]));

    [Theory]
    [InlineData("Point(44.5136 40.1811)", true)]
    [InlineData("Point(44.5136)", false)]
    [InlineData("Point(44.5 95)", false)]
    [InlineData("", false)]
    public void ParsesWktPoints(string wkt, bool valid)
    {
        var point = WikidataPlaceParser.ParsePoint(wkt);
        Assert.Equal(valid, point.HasValue);
        if (valid) Assert.Equal((40.1811m, 44.5136m), point!.Value);
    }

    [Fact]
    public void BuildsQueriesWithInvariantNumbersAndOnlyItemIds()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var nearby = WikidataPlaceParser.NearbyItemsQuery(40.1811m, 44.5136m, 12m, 600);
            Assert.Contains("Point(44.5136 40.1811)", nearby, StringComparison.Ordinal);
            Assert.Contains("\"12\"", nearby, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        var classes = WikidataPlaceParser.TypeClassesQuery(["Q2977", "Q2977", "} DROP", "P31"]);
        Assert.Contains("VALUES ?t { wd:Q2977 }", classes, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP", classes, StringComparison.Ordinal);
    }

    [Fact]
    public void MeasuresDistanceAndBoundingBox()
    {
        // Republic Square to the Cascade in Yerevan is about 1.4 km.
        var distance = GeoDistance.Kilometers(40.1777m, 44.5126m, 40.1910m, 44.5155m);
        Assert.InRange(distance, 1.3, 1.6);

        var (minLatitude, maxLatitude, minLongitude, maxLongitude) = GeoDistance.BoundingBox(40.1811m, 44.5136m, 12m);
        Assert.InRange(40.1811m + 0.1m, minLatitude, maxLatitude);
        Assert.InRange(44.5136m + 0.13m, minLongitude, maxLongitude);
        Assert.True(maxLatitude - minLatitude < 0.25m);
    }

    [Fact]
    public void PlaceRejectsInvalidData()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Throws<ArgumentOutOfRangeException>(() => new Place(Guid.NewGuid(), "Q1", "wikidata", "Name", null, 91m, 0m, PlaceCategory.Park, 1, now));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Place(Guid.NewGuid(), "Q1", "wikidata", "Name", null, 0m, 0m, PlaceCategory.Park, -1, now));
        Assert.Throws<ArgumentException>(() => new Place(Guid.NewGuid(), "Q1", "wikidata", " ", null, 0m, 0m, PlaceCategory.Park, 1, now));

        var place = new Place(Guid.NewGuid(), "Q1", "wikidata", " Park ", " ", 1m, 2m, PlaceCategory.Park, 4, now);
        Assert.Equal("Park", place.EnglishName);
        Assert.Null(place.ArabicName);
    }

    [Fact]
    public void AreaFreshnessUsesMaxAge()
    {
        var fetched = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var area = new PlaceArea(Guid.NewGuid(), Guid.NewGuid(), 12m, 10, fetched);
        Assert.True(area.IsFresh(fetched.AddDays(29), PlaceCatalogService.MaxAge));
        Assert.False(area.IsFresh(fetched.AddDays(31), PlaceCatalogService.MaxAge));
    }
}

public sealed class GooglePlacesRequestTests
{
    [Fact]
    public void FindPlaceRestrictsTheSearchToAboutHalfAKilometre()
    {
        var body = JsonSerializer.SerializeToElement(GooglePlacesRequests.FindPlace("National Museum of Beirut", 33.8781m, 35.5153m));
        Assert.Equal("National Museum of Beirut", body.GetProperty("textQuery").GetString());
        Assert.Equal(1, body.GetProperty("pageSize").GetInt32());
        var rectangle = body.GetProperty("locationRestriction").GetProperty("rectangle");
        var low = rectangle.GetProperty("low");
        var high = rectangle.GetProperty("high");
        Assert.InRange(high.GetProperty("latitude").GetDecimal() - low.GetProperty("latitude").GetDecimal(), 0.008m, 0.010m);
        Assert.True(low.GetProperty("longitude").GetDecimal() < 35.5153m && high.GetProperty("longitude").GetDecimal() > 35.5153m);
    }

    [Fact]
    public void NearbyUsesAKindSpecificQueryAndTheUsersLanguage()
    {
        var body = JsonSerializer.SerializeToElement(GooglePlacesRequests.Nearby(NearbyServiceKind.Exchange, 33.8781m, 35.5153m, "ar"));
        Assert.Equal("currency exchange", body.GetProperty("textQuery").GetString());
        Assert.Equal("ar", body.GetProperty("languageCode").GetString());
        Assert.Equal(1500, body.GetProperty("locationBias").GetProperty("circle").GetProperty("radius").GetDouble());
        Assert.Equal("en", JsonSerializer.SerializeToElement(GooglePlacesRequests.Nearby(NearbyServiceKind.Food, 0, 0, "en")).GetProperty("languageCode").GetString());
    }

    [Fact]
    public void ParsesNearbyResultsNearestFirstAndDropsFarOrIncompleteOnes()
    {
        using var document = JsonDocument.Parse("""
            {"places":[
              {"id":"far","displayName":{"text":"Far away"},"location":{"latitude":34.5,"longitude":35.5},"googleMapsUri":"https://maps.google.com/?cid=1"},
              {"id":"b","displayName":{"text":"Second"},"location":{"latitude":33.884,"longitude":35.515},"rating":4.2,"userRatingCount":310,"priceLevel":"PRICE_LEVEL_MODERATE","currentOpeningHours":{"openNow":true},"formattedAddress":"Beirut"},
              {"id":"a","displayName":{"text":"First"},"location":{"latitude":33.879,"longitude":35.515},"googleMapsUri":"https://maps.google.com/?cid=2"},
              {"id":"noname","location":{"latitude":33.879,"longitude":35.515}}
            ]}
            """);
        var results = GooglePlacesRequests.ParseNearby(document.RootElement, 33.8781m, 35.5153m);

        Assert.Equal(["First", "Second"], results.Select(item => item.Name));
        Assert.Equal("https://maps.google.com/?cid=2", results[0].MapsUrl);
        var second = results[1];
        Assert.Equal(4.2, second.Rating);
        Assert.Equal(310, second.RatingCount);
        Assert.Equal("2", second.PriceLevel);
        Assert.True(second.OpenNow);
        Assert.Equal("https://www.google.com/maps/search/?api=1&query=Second&query_place_id=b", second.MapsUrl);
    }

    [Fact]
    public void ReadsTheFirstPlaceIdOrNull()
    {
        using var found = JsonDocument.Parse("""{"places":[{"id":"ChIJ123"}]}""");
        using var empty = JsonDocument.Parse("{}");
        Assert.Equal("ChIJ123", GooglePlacesRequests.FirstPlaceId(found.RootElement));
        Assert.Null(GooglePlacesRequests.FirstPlaceId(empty.RootElement));
    }

    [Fact]
    public void GoogleCheckStateIsTracked()
    {
        var now = DateTimeOffset.UtcNow;
        var place = new Place(Guid.NewGuid(), "Q1", "wikidata", "Museum", null, 1m, 1m, PlaceCategory.Museum, 3, now);
        Assert.True(place.NeedsGoogleCheck(now, PlaceCatalogService.GoogleCheckMaxAge));
        place.MarkGoogleChecked(" ChIJ1 ", now);
        Assert.Equal("ChIJ1", place.GooglePlaceId);
        Assert.False(place.NeedsGoogleCheck(now.AddDays(10), PlaceCatalogService.GoogleCheckMaxAge));
        place.MarkGoogleChecked(null, now);
        Assert.Null(place.GooglePlaceId);
    }
}
