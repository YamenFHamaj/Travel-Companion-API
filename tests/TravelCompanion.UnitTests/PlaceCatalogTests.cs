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

public sealed class OpenStreetMapTests
{
    private static Dictionary<string, string> Tags(params (string Key, string Value)[] tags) => tags.ToDictionary(tag => tag.Key, tag => tag.Value);

    [Fact]
    public void AmenityQueryCoversEveryKindInTheBox()
    {
        var query = OverpassQueries.Amenities(33.86m, 35.5m, 33.88m, 35.52m);
        Assert.Contains("(33.86,35.5,33.88,35.52)", query, StringComparison.Ordinal);
        Assert.Contains("restaurant|cafe|fast_food|hospital|clinic|doctors|pharmacy|bureau_de_change|bank", query, StringComparison.Ordinal);
        Assert.Contains("playground", query, StringComparison.Ordinal);
        Assert.Contains("out center tags", query, StringComparison.Ordinal);
    }

    [Fact]
    public void ClassifiesAmenitiesAndSkipsUselessOnes()
    {
        Assert.Equal((NearbyServiceKind.Food, "restaurant"), OverpassQueries.Classify(Tags(("amenity", "restaurant"), ("name", "Barbar"))));
        Assert.Null(OverpassQueries.Classify(Tags(("amenity", "restaurant"))));
        Assert.Equal((NearbyServiceKind.Medical, "pharmacy"), OverpassQueries.Classify(Tags(("amenity", "pharmacy"))));
        Assert.Equal((NearbyServiceKind.Kids, "playground"), OverpassQueries.Classify(Tags(("leisure", "playground"))));
        Assert.Equal((NearbyServiceKind.Exchange, "bureau_de_change"), OverpassQueries.Classify(Tags(("amenity", "bureau_de_change"))));
        Assert.Null(OverpassQueries.Classify(Tags(("amenity", "parking"), ("name", "Lot"))));
    }

    [Theory]
    [InlineData("{\"version\":0.6,\"elements\":[]}", true, true)]
    [InlineData("<html>This Overpass API server is currently at capacity</html>", true, false)]
    [InlineData("node|1|Q2", false, true)]
    [InlineData("<?xml version=\"1.0\"?><osm>error</osm>", false, false)]
    public void RecognisesOverpassErrorPages(string body, bool json, bool valid) => Assert.Equal(valid, OverpassQueries.LooksValid(body, json));

    [Fact]
    public void ParsesNodesAndWayCentresOnce()
    {
        using var document = JsonDocument.Parse("""
            {"elements":[
              {"type":"node","id":1,"lat":33.87,"lon":35.51,"tags":{"amenity":"cafe","name":"A"}},
              {"type":"way","id":2,"center":{"lat":33.88,"lon":35.52},"tags":{"leisure":"playground"}},
              {"type":"node","id":1,"lat":33.87,"lon":35.51},
              {"type":"relation","id":3}
            ]}
            """);
        var features = OverpassQueries.ParseFeatures(document.RootElement);
        Assert.Equal(["node/1", "way/2"], features.Select(feature => feature.Key));
        Assert.Equal(33.88m, features[1].Latitude);
        Assert.Equal("A", features[0].Tags["name"]);
    }

    [Fact]
    public void ParsesWikidataTagsIncludingSeveralIdsPerElement()
    {
        var tags = OverpassQueries.ParseWikidataCsv("node|10|Q1\nway|20|Q2;Q3\nbroken line\nrelation|x|Q4\n");
        Assert.Equal("node/10", tags["Q1"]);
        Assert.Equal("way/20", tags["Q3"]);
        Assert.False(tags.ContainsKey("Q4"));
    }

    private static MapFeature Feature(string key, decimal latitude, decimal longitude, string name, string? arabic = null)
    {
        var tags = new Dictionary<string, string> { ["name"] = name };
        if (arabic is not null) tags["name:ar"] = arabic;
        return new MapFeature(key, latitude, longitude, tags);
    }

    [Fact]
    public void MatchesArabicSpellingVariantsNearby()
    {
        var city = OsmNameMatcher.CityWords("Beirut", "بيروت");
        var features = new[] { Feature("way/1", 33.8805m, 35.4855m, "مسجد الفاروق") };
        Assert.Equal("way/1", OsmNameMatcher.FindMatch("Al-Farouq Mosque", "جامع الفاروق", 33.8800m, 35.4850m, features, city)?.Key);
        Assert.Equal("node/2", OsmNameMatcher.FindMatch("Nejmeh Square", "ساحة النجمة", 33.8970m, 35.5050m, [Feature("node/2", 33.8971m, 35.5051m, "ساحة النجمة", "ساحة النجمة")], city)?.Key);
    }

    [Fact]
    public void DoesNotMatchOnTheCityNameGenericWordsOrDistance()
    {
        var city = OsmNameMatcher.CityWords("Beirut", "بيروت");
        Assert.Null(OsmNameMatcher.FindMatch("Beirut Art Center", "مركز بيروت للفن", 33.88m, 35.52m, [Feature("node/1", 33.8801m, 35.5201m, "Station Beirut")], city));
        Assert.Null(OsmNameMatcher.FindMatch("Sursock Museum", null, 33.89m, 35.51m, [Feature("node/2", 33.8901m, 35.5101m, "National Museum")], city));
        Assert.Null(OsmNameMatcher.FindMatch("Sursock Museum", null, 33.89m, 35.51m, [Feature("node/3", 33.8950m, 35.51m, "Sursock Museum")], city));
    }

    [Fact]
    public void TilesCoverTheSearchCircle()
    {
        var tiles = MapTiles.Covering(33.8799m, 35.5199m, NearbyServicesFinder.SearchRadiusKm);
        Assert.True(tiles.Count >= 4);
        Assert.Contains(tiles, tile => tile.Contains(33.8799m, 35.5199m));
        Assert.Contains(tiles, tile => tile.Key == "1693:1775");
        Assert.All(tiles, tile => Assert.Equal(0.02m, tile.North - tile.South));
    }

    [Fact]
    public void PicksHospitalsBeforeCloserPharmacies()
    {
        var now = DateTimeOffset.UtcNow;
        MapAmenity Amenity(string key, string subtype) => new(Guid.NewGuid(), key, NearbyServiceKind.Medical, subtype, 1m, 1m, now);
        var nearby = new List<(MapAmenity Amenity, double Distance)>
        {
            (Amenity("node/1", "pharmacy"), 0.1), (Amenity("node/2", "pharmacy"), 0.2), (Amenity("node/3", "hospital"), 0.9), (Amenity("node/4", "doctors"), 0.3)
        };
        Assert.Equal(["node/3", "node/1", "node/2", "node/4"], NearbyServicesFinder.Pick(NearbyServiceKind.Medical, nearby).Select(item => item.Amenity.OsmKey));
    }

    [Fact]
    public void MapCheckStateIsTracked()
    {
        var now = DateTimeOffset.UtcNow;
        var place = new Place(Guid.NewGuid(), "Q1", "wikidata", "Museum", null, 1m, 1m, PlaceCategory.Museum, 3, now);
        Assert.True(place.NeedsMapCheck(now, PlaceCatalogService.MapCheckMaxAge));
        place.MarkMapChecked(" node/5 ", now);
        Assert.Equal("node/5", place.OsmKey);
        Assert.False(place.NeedsMapCheck(now.AddDays(10), PlaceCatalogService.MapCheckMaxAge));
        place.MarkMapChecked(null, now);
        Assert.Null(place.OsmKey);
    }
}
