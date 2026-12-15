# Architecture

The backend is a modular monolith using Clean Architecture.

```text
API → Application → Domain
API → Infrastructure → Application / Domain
```

- **Domain** has no dependencies and will own travel business rules.
- **Application** will contain use cases and interfaces.
- **Infrastructure** implements persistence and external integrations.
- **API** is the composition root, HTTP boundary and configuration host.

Sprint 1 maps the future frontend contract only: profiles, trips, destinations, traveller categories, itinerary days/stops, accommodation and budget expenses. No such entities are persisted yet.

## Trip itinerary

`trip_stops` holds each trip's daily itinerary as ordered stops (`DayIndex`, `Position`). Clients replace the whole itinerary with `PUT /api/v1/trips/{id}/itinerary`, sending the `expectedVersion` they last read; `Trip.ItineraryVersion` is an EF concurrency token, so a stale version, including a lost race between two requests, returns `409` with `currentVersion`. Fields the API does not model are kept in the `Extras` jsonb column and returned unchanged. `PUT /api/v1/trips/{id}` updates trip basics and replaces destinations.

## Place catalog

`PlaceCatalogService` resolves a trip city through the GeoNames-backed `cities` table, then returns stored `places` within 12 km. A `place_areas` row records when a city was imported; when it is missing or older than 30 days, `WikidataPlaceSource` fetches candidates (one nearby query, plus a type-to-class query whose results are cached in memory) and the service upserts them by `(Source, ExternalId)`. Failed refreshes fall back to stored rows; a city with no stored rows and an unreachable source returns `503`. The source sits behind `IPlaceSource`, so a Google Places or OpenStreetMap source can be added later without changing the planner.

`PlaceCatalogService` then checks the city's most documented unchecked places against OpenStreetMap through `IMapDataSource` (`OverpassClient`, which tries several public Overpass mirrors): by the map's `wikidata` tags, then by a distinctive shared name word within 250 m (`OsmNameMatcher`, which ignores the city's own name and generic words such as museum or mosque). Places not found are left out; when Overpass is down, places stay unchecked and are offered as before. `NearbyServicesFinder` imports OpenStreetMap amenities per ~2 km tile (`map_amenity_tiles`, `map_amenities`) and serves them from the database for 30 days. Settlements (Wikidata human settlement or administrative area) are never imported as places.
