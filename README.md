# Case Management

.NET solution for a case queue. The solution file is at the repository root. Each application is its own project under `src`, so the API and the Blazor UI can be published to separate Azure App Services.

```text
CaseMgmt.sln
src/
  CaseMgmt.Api/          ASP.NET Core Web API
  CaseMgmt.Web/          Blazor Web App (Interactive Server)
  CaseMgmt.Contracts/    Shared request and response types
```

`CaseMgmt.Web` calls `CaseMgmt.Api` over HTTP. The two apps do not reference each other. They share `CaseMgmt.Contracts` so a case looks the same on both sides.

Local development uses SQLite. An Azure deployment uses Azure SQL through the `CaseDb` connection string.

## Run locally

Use the .NET 10 SDK.

```bash
dotnet run --project src/CaseMgmt.Api --launch-profile http
dotnet run --project src/CaseMgmt.Web --launch-profile http
```

- API: http://localhost:5080
- UI: http://localhost:5081
- Health: http://localhost:5080/health and http://localhost:5081/health
- OpenAPI document (Development only): http://localhost:5080/openapi/v1.json

The API creates `src/CaseMgmt.Api/App_Data/casemgmt.db` on first launch and loads a few sample cases. Delete that file to start over.

## Azure App Services

Create one Linux App Service for the API and one for the Blazor app. Both target `net10.0`. Publish each project on its own; do not publish the solution as a single site.

```bash
dotnet publish src/CaseMgmt.Api/CaseMgmt.Api.csproj -c Release -o ./artifacts/api
dotnet publish src/CaseMgmt.Web/CaseMgmt.Web.csproj -c Release -o ./artifacts/web
```

Deploy each folder to its App Service (zip deploy, `az webapp deploy`, or a GitHub Action). On the API app, set:

| App setting | Value |
| --- | --- |
| `Database__Provider` | `SqlServer` |
| `ConnectionStrings__CaseDb` | Azure SQL connection string |
| `Cors__AllowedOrigins__0` | `https://<web-app-name>.azurewebsites.net` |

On the web app, set:

| App setting | Value |
| --- | --- |
| `Api__BaseUrl` | `https://<api-app-name>.azurewebsites.net` |

`appsettings.Production.json` already selects SQL Server for the API and expects `Api__BaseUrl` for the UI. Azure App Service application settings override those values. Point the platform health check at `/health` for each app. The apps honor `X-Forwarded-Proto`, which App Service sends when TLS ends at the front end.

Sample data is loaded only when `ASPNETCORE_ENVIRONMENT` is `Development`. The first production start creates an empty database.
