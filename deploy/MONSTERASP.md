# MonsterASP.NET release checklist

1. Create a Microsoft SQL Server database in the hosting panel.
2. Apply `sql/Nuvexa.sql` to that database.
3. Publish the API:
   `dotnet publish ../src/Nuvexa.Api/Nuvexa.Api.csproj -c Release -o publish`
4. Upload everything inside `publish/` with the provider's publish profile or SFTP.
5. Configure `ConnectionStrings__SqlServer`, `Cors__AllowedOrigins__0`, `ADMIN_EMAIL`, and `ADMIN_INITIAL_PASSWORD` outside source control.
6. Restart the application and verify `/health`, `/api/public/properties?locale=en`, and `/api/public/projects?locale=en`.
7. Put the final API URL into all three Vercel environments: Production, Preview, and Development as appropriate.
