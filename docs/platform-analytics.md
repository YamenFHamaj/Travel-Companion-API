# Platform analytics

The admin analytics API is available only to `Admin` and `SuperAdmin` roles under `/api/v1/admin/analytics`.

## Truthful data boundaries

- User, trip, destination and itinerary-stop totals are read from existing database records.
- DAU, WAU, MAU, returning users and activity feeds use `activity_events`. Tracking begins when the migration is applied; no historical activity is backfilled.
- Existing trips do not have lifecycle fields, so the API reports them as **unclassified** rather than inventing draft, published, completed or cancelled counts.
- Existing stops have no durable reference to a place catalog record. The top-place endpoint therefore ranks stop names and reports saved/visited as unavailable until explicit place interactions are added.
- Events contain only IDs, event type, bounded entity identifiers and non-sensitive aggregate metadata. They never contain credentials, emails, tokens, IP addresses or free-form content.

## Endpoint summary

- `GET /api/v1/admin/analytics/overview?fromUtc=&toUtc=`
- `GET /api/v1/admin/analytics/trends?fromUtc=&toUtc=`
- `GET /api/v1/admin/analytics/destinations?language=ar&countryCode=&fromUtc=&toUtc=`
- `GET /api/v1/admin/analytics/activity?eventType=&page=&pageSize=`
- `GET /api/v1/admin/analytics/places?fromUtc=&toUtc=`

Read-heavy overview, trends, destinations and places aggregates have a five-minute in-process cache. All date boundaries are UTC.
