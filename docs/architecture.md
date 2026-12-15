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
