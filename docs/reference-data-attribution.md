# Reference-data attribution

## Visa requirements baseline

The scheduled `VisaRequirementReferenceRefreshWorker` imports only records marked as tier-1 government sources from [Visa Map open data](https://visamap.app/data/).

- Attribution: **Visa Map (visamap.app), Micky Dollimore**.
- Licence: free to reuse with attribution; individual linked sources retain their own terms.
- Wikipedia-derived and non-government-source rows are not imported.
- The data is a reference baseline, not legal or immigration advice. Imported records are stored as `SourceCited`, not `Verified`; users must open the linked government source before travel.

## Country languages and calling codes

The scheduled `TravelGuideReferenceRefreshWorker` imports official languages and international calling codes from [mledoze/countries](https://github.com/mledoze/countries) at most once every 7 days.

- Attribution: **mledoze/countries contributors**.
- Licence: [Open Database License (ODbL) 1.0](https://github.com/mledoze/countries/blob/master/LICENSE); the attribution must remain visible where the data is shown.
- Only `languages` and `idd` are imported. Payment, transport and culture guidance remain general placeholders and are labelled as such in the UI.

## Places for the smart planner

`GET /api/v1/places` imports notable places around a trip city from the [Wikidata Query Service](https://query.wikidata.org/) the first time a city is requested, stores them in `places`, and serves them from PostgreSQL for 30 days before refreshing. If a refresh fails, the stored places stay in use.

- Licence: Wikidata structured data is [CC0 1.0](https://www.wikidata.org/wiki/Wikidata:Licensing); no attribution is required, but the UI names Wikidata as the source.
- Imported: item id, English and Arabic labels, coordinates, a category derived from the item's types, and the number of Wikipedia language editions (used as a popularity signal). Demolished places are skipped.
- Not imported: ratings, reviews, opening hours or prices.
- Requests identify the client with a User-Agent as Wikimedia asks, and at most two imports run at once.

## Google Places (optional)

When `GooglePlaces__ApiKey` is set, the API uses the [Google Places API (New)](https://developers.google.com/maps/documentation/places/web-service/op-overview):

- **Place verification:** each planned place is looked up by name within about 500 m of its coordinates with the IDs-only text search (free SKU). The Google place ID is stored, as Google permits, and re-checked after 180 days. Places Google cannot find are no longer offered to the planner.
- **Nearby services:** `GET /api/v1/places/nearby` returns live restaurants, medical care, currency exchange or kids' activities around a stop, with rating, price level and open-now status. These results are billed per request and are never stored or cached, as the Google Maps Platform terms require. The UI shows the Google Maps attribution next to them.
- Without a key, verification is skipped (`verification: "none"`) and the app links to Google Maps searches centred on each stop's coordinates.
