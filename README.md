# Travel Companion API

Production-oriented backend foundation for the Travel Companion frontend. Sprint 1 establishes the API runtime, PostgreSQL connectivity, migrations, health checks, diagnostics, Docker, tests and CI. It deliberately does not contain authentication or trip business features.

## Quick start

1. Copy `.env.example` to `.env` and set a local PostgreSQL password.
2. Run `docker compose up --build`.
3. Open `http://localhost:8081/swagger` in Development.

Useful endpoints:

- `GET http://localhost:8081/health/live` — process liveness.
- `GET http://localhost:8081/health/ready` — PostgreSQL readiness.
- `GET http://localhost:8081/api/v1` — foundation metadata.

For local commands, migrations and deployment details, see [`docs/local-development.md`](docs/local-development.md), [`docs/database.md`](docs/database.md), and [`docs/deployment.md`](docs/deployment.md).
