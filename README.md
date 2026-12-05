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

Local development uses SQLite. Beta and production use Azure SQL through the `CaseDb` connection string.

## Run locally

Use the .NET 10 SDK and Node.js. From the repository root, these commands start both the API and the Blazor app, stop them, and show whether they are running:

```bash
npm run local:apps:all:start
npm run local:apps:all:status
npm run local:apps:all:stop
```

`start` waits until both health checks succeed. The apps run in the background, and their logs are written to files:

```bash
tail -f .local/apps/api.log .local/apps/web.log
```

- API: http://localhost:5080
- UI: http://localhost:5081
- Health: http://localhost:5080/health and http://localhost:5081/health
- OpenAPI document (Development and Beta): http://localhost:5080/openapi/v1.json

The launch profiles set `ASPNETCORE_ENVIRONMENT` to `Development`. To run one project in the foreground instead, use:

```bash
dotnet run --project src/CaseMgmt.Api --launch-profile http
dotnet run --project src/CaseMgmt.Web --launch-profile http
```

The API creates `src/CaseMgmt.Api/App_Data/casemgmt.db` on first launch and loads a few sample cases. Delete that file to start over.

## Environments

Each app reads `appsettings.json`, then `appsettings.{Environment}.json`. Set `ASPNETCORE_ENVIRONMENT` to one of these names:

| Environment | Setting | API data | Web API address |
| --- | --- | --- | --- |
| Dev | `Development` | SQLite file | `http://localhost:5080` |
| Beta | `Beta` | Azure SQL, from `ConnectionStrings__CaseDb` | `Api__BaseUrl` app setting |
| Prod | `Production` | Azure SQL, from `ConnectionStrings__CaseDb` | `Api__BaseUrl` app setting |

Sample cases are seeded only in Development.

## Azure App Services

Create one Linux App Service for the API and one for the Blazor app in each environment you deploy. Both target `net10.0`. Publish each project on its own; do not publish the solution as a single site.

```bash
dotnet publish src/CaseMgmt.Api/CaseMgmt.Api.csproj -c Release -o ./artifacts/api
dotnet publish src/CaseMgmt.Web/CaseMgmt.Web.csproj -c Release -o ./artifacts/web
```

Deploy each folder to its App Service (zip deploy, `az webapp deploy`, or a GitHub Action). On the API app, set:

| App setting | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Beta` or `Production` |
| `Database__Provider` | `SqlServer` |
| `ConnectionStrings__CaseDb` | Azure SQL connection string |
| `Cors__AllowedOrigins__0` | `https://<web-app-name>.azurewebsites.net` |

On the web app, set:

| App setting | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Beta` or `Production` |
| `Api__BaseUrl` | `https://<api-app-name>.azurewebsites.net` |

`appsettings.Beta.json` and `appsettings.Production.json` select SQL Server for the API and leave `Api__BaseUrl` empty for the UI. Azure App Service application settings override those values. Point the platform health check at `/health` for each app. The apps honor `X-Forwarded-Proto`, which App Service sends when TLS ends at the front end.

## Logs

The API writes a start line and a completion line for every HTTP request, including the status code and duration. The Blazor app does the same for every call it makes to the API. Both apps log the environment as they start, and again when the host is listening. Connection strings are not written to the log.

When you use `npm run local:apps:all:start`, those lines are in `.local/apps/api.log` and `.local/apps/web.log`. A foreground `dotnet run` prints them in that terminal. In Azure App Service they also go to the platform diagnostic log, because that host sets `WEBSITE_SITE_NAME`. In the portal, open the app, then **Monitoring** > **App Service logs**, turn **Application Logging (Filesystem)** on, and set the level to **Information**. **Log stream** then shows startup and each API call. The same files are under `/home/LogFiles`.
