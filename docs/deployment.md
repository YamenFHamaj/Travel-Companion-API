# Deployment

Deploy the API container and PostgreSQL as separate services. Railway is the initial target; it supplies a public HTTPS URL for the API while PostgreSQL remains private.

Required production variables:

```text
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__TravelCompanion=<private PostgreSQL connection string>
Cors__AllowedOrigins__0=https://yamenfhamaj.github.io
```

Do not commit production secrets. Configure them in the hosting provider. Keep `/swagger` Development-only; monitor `/health/live` and `/health/ready` from the host.
