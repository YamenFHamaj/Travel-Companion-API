# Database

PostgreSQL is accessed only through `AppDbContext` in Infrastructure. Timestamps added in future entities must use UTC (`DateTimeOffset.UtcNow`).

Create and apply migrations only with a configured local connection string:

```powershell
dotnet tool restore
dotnet ef migrations add InitialInfrastructure --project src/TravelCompanion.Infrastructure --startup-project src/TravelCompanion.Api
dotnet ef database update --project src/TravelCompanion.Infrastructure --startup-project src/TravelCompanion.Api
```

Production migrations are an explicit deployment step. The API never applies schema migrations automatically at startup.
