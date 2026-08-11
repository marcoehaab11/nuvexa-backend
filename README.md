# NUVEXA Backend

ASP.NET Core 10 API and Microsoft SQL Server persistence for NUVEXA Properties. The project uses EF Core, ASP.NET Core Identity, role-protected admin endpoints, CORS, rate limiting, and production seed data.

## Local development

Set `ConnectionStrings__SqlServer`, `ADMIN_EMAIL`, and `ADMIN_INITIAL_PASSWORD`, then run:

```bash
dotnet run --project src/Nuvexa.Api
```

The health endpoint is `/health`. Public data is exposed below `/api/public`; protected administration endpoints are below `/api/admin`.

## MonsterASP.NET

1. Create a SQL Server database.
2. Apply `deploy/sql/Nuvexa.sql`.
3. Set the environment values documented in `.env.example` using the hosting control panel.
4. Publish with `dotnet publish src/Nuvexa.Api/Nuvexa.Api.csproj -c Release -o deploy/publish`.
5. Upload `deploy/publish` using the MonsterASP publish profile, Web Deploy, or SFTP.

Additional details are in `deploy/MONSTERASP.md`.

## Checks

```bash
dotnet build Nuvexa.slnx -c Release
dotnet test Nuvexa.slnx -c Release
```
