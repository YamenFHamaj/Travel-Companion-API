# Local development

## Prerequisites

- .NET SDK 10.0.103 or a compatible patch.
- Docker Desktop.

## Run with Docker

```powershell
Copy-Item .env.example .env
# Set POSTGRES_PASSWORD in .env
docker compose up --build
```

The API is available at `http://localhost:8081`. Swagger is enabled only when `ASPNETCORE_ENVIRONMENT=Development`.

## Run the API from the host

Start PostgreSQL with `docker compose up postgres -d`, then set `ConnectionStrings__TravelCompanion` in your shell and run:

```powershell
dotnet run --project src/TravelCompanion.Api
```

Run all tests with `dotnet test TravelCompanion.slnx`.
