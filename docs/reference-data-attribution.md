# Reference-data attribution

## Exchange rates

The scheduled `ExchangeRateRefreshWorker` refreshes USD reference rates every 12 hours from the open endpoint of [ExchangeRate-API](https://www.exchangerate-api.com) (no key, updated daily, 160+ currencies including AED, SAR, AMD, SYP, EGP, JOD and LBP). When it is unavailable the worker falls back to [Frankfurter](https://frankfurter.dev) (European Central Bank rates, about 30 currencies); currencies a source does not cover keep their previous value, and the job summary names them.

- Attribution: **Rates By Exchange Rate API**, linked to exchangerate-api.com, shown under the currency picker as its [terms](https://www.exchangerate-api.com/terms) require.
- Rates are indicative reference values for budgeting, not prices for a transaction.

## Cities

The scheduled `CityReferenceRefreshWorker` imports cities with 15,000+ inhabitants from the [GeoNames](https://www.geonames.org/) `cities15000` dump once a week.

- Licence: [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Attribution: **GeoNames (geonames.org)**.
- Stored: GeoNames id, ASCII English name (Hamah, not Ḩamāh), coordinates and population. City sections (feature code PPLX, such as Yerevan's districts) and historical or abandoned places are left out.
- Arabic names: the Arabic [Wikidata](https://www.wikidata.org/) label (CC0) of the item carrying the city's GeoNames id, cleaned of diacritics and disambiguation; failing that, the likeliest Arabic alternate name in GeoNames; failing that, the English name. Names from the seed or an editor (`ArabicNameSource = curated`) are never replaced. Only cities without a curated or Wikidata name are looked up, so after the first run a refresh asks Wikidata about new cities only.
- A few destinations below the population threshold (Garni, Petra, AlUla, Cappadocia) are added by the worker with fixed coordinates.
- The picker (`GET /api/v1/reference/countries/{code}/cities`) lists a country's main tourism cities first, then the rest by population, up to 300.

## Travel advice

`GET /api/v1/reference/countries/{code}/advisory` returns the UK Foreign, Commonwealth & Development Office travel advice for a country from the public [gov.uk Content API](https://www.gov.uk/api/content/foreign-travel-advice), stored in `travel_advisories` and refreshed when older than 12 hours (the stored copy is used while gov.uk is unreachable).

- Licence: [Open Government Licence v3.0](https://www.nationalarchives.gov.uk/doc/open-government-licence/version/3/). Attribution shown in the UI: "Contains public sector information licensed under the Open Government Licence v3.0".
- Kept: the alert statuses (shown as a level the UI translates) and the warnings, safety, local laws, entry requirements and health sections as plain text. The text stays in English as published.
- The route and border card and the trip alerts window read it for every country of the trip, together with the visa status for the traveller's nationality.

## Price estimates

The scheduled `CountryPriceLevelRefreshWorker` imports each country's price level monthly from the [World Bank](https://data.worldbank.org/) (CC BY 4.0): the PPP conversion factor for private consumption (`PA.NUS.PRVT.PP`) over the official exchange rate (`PA.NUS.FCRF`) for the latest year with both.

- `PriceEstimator` scales a typical United States price for the kind of place (meal, drink, hotel night by stars, consultation, attraction ticket) by that level and converts it with the stored exchange rate. Results are ranges rounded to two significant figures and always labelled as estimates; OpenStreetMap has no prices.
- Hotels use at least 0.3 as the level, because travellers pay tourist room prices.

## How the workers are scheduled

All reference workers share `ScheduledReferenceWorker`: every 5 minutes each one records a heartbeat (the admin dashboard marks a worker unhealthy after 15 minutes without one, and shows only its latest process) and starts a refresh only when its last success is older than its interval (exchange rates 12 hours, visa data 1 day, cities and country facts 7 days) and no attempt started in the last hour. The schedule is read from `reference_refresh_jobs`, so restarting the API does not download the datasets again.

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

## OpenStreetMap

The API reads [OpenStreetMap](https://www.openstreetmap.org/) data through public [Overpass API](https://wiki.openstreetmap.org/wiki/Overpass_API) servers (several mirrors are tried in turn, because any one is often busy) and stores what it needs.

- Licence: [Open Database License (ODbL) 1.0](https://www.openstreetmap.org/copyright). Attribution: **© OpenStreetMap contributors**, shown in the UI next to the data.
- **Place verification:** after a city's places are imported, each of the most documented ones is looked for on the map, by the element's `wikidata` tag first and otherwise by a distinctive shared name word within 250 m. The matching element key is stored; places not found are no longer offered to the planner. Checks are repeated after 180 days.
- **Nearby services:** restaurants, cafés, fast food, hospitals, clinics, doctors, pharmacies, exchange offices, banks, playgrounds and family attractions are imported per ~2 km map tile on first use and served from PostgreSQL for 30 days. Stored fields: name (also Arabic and English), type, cuisine, opening hours, phone, website, coordinates.
- OpenStreetMap has no ratings or reviews; the UI links to Google Maps (a plain link, no API) for those.
