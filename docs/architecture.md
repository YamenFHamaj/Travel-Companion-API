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
