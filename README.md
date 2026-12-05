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

Create one Linux container App Service for the API and one for the Blazor app in each environment. Both images listen on port 8080. GitHub Actions builds them from `CICD/Images/Api/Dockerfile` and `CICD/Images/Web/Dockerfile`, pushes them to Azure Container Registry, and deploys the images you name.

The solution build does not choose an environment. It runs on pushes to `main`, `develop`, and `feature/**`, and on pull requests. The ACR publish and App Service deploy workflows are manual, and each asks you to select `Development`, `Beta`, or `Production`. That run uses the GitHub Environment of the same name, so the registry and the App Service names can differ per environment. Create those three GitHub Environments and give each one:

| Kind | Name | Used by |
| --- | --- | --- |
| Secret | `AZURE_CLIENT_ID` | ACR publish and App Service deploy |
| Secret | `AZURE_TENANT_ID` | ACR publish and App Service deploy |
| Secret | `AZURE_SUBSCRIPTION_ID` | ACR publish and App Service deploy |
| Variable | `ACR_NAME` | ACR publish |
| Variable | `ACR_LOGIN_SERVER` | ACR publish, for example `myregistry.azurecr.io` |
| Variable | `AZURE_RESOURCE_GROUP` | App Service deploy |
| Variable | `API_APP_NAME` | App Service deploy |
| Variable | `WEB_APP_NAME` | App Service deploy |

The Azure identity is a federated credential for this repository. It needs `AcrPush` on the registry. Each App Service uses a managed identity with `AcrPull` on that registry.

| Workflow | When it runs | What it does |
| --- | --- | --- |
| `.github/workflows/ci.yaml` | Push to `main`, `develop`, or `feature/**`, a pull request, or a manual rerun | Builds the solution. No environment is selected. |
| `.github/workflows/ci-azure-acr-publish.yaml` | Manual only | Builds the Docker images and pushes `casemgmt-api` and `casemgmt-web`, tagged with the commit SHA and the environment name. |
| `.github/workflows/ci-azure-apps-service-deploy.yaml` | Manual only | Deploys the two ACR images you paste in, for example `myregistry.azurecr.io/casemgmt-api:beta`. |

The publish run lists the image names in its summary. Paste one API image and one Web image into the deploy run. The deploy workflow sets `ASPNETCORE_ENVIRONMENT` to the environment you selected and `WEBSITES_PORT` to `8080`. It does not change the connection string or the API address. Set those on the App Service. On the API app, set:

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

Both apps write logs with the standard ASP.NET Core console logger. `appsettings.json` turns that logger on for every environment:

- `Logging:LogLevel:CaseMgmt.Api` and `CaseMgmt.Web` are `Information`, so startup lines and each API call are included. Development overrides those categories to `Debug`.
- `Microsoft.AspNetCore` stays at `Warning`, and `Microsoft.Hosting.Lifetime` stays at `Information`, so the "listening on" line is kept and the rest of the framework stays quiet.
- `Logging:Console` uses the simple formatter, one event per line, with a UTC timestamp.

The API records every HTTP request in `RequestLoggingMiddleware`: method and path when the call starts, then status code and duration when it finishes. `CasesController` also logs each list, load, create, update, and note with `ILogger<CasesController>`. Those lines use the same pipeline, so they appear in the console, `.local/apps/api.log`, and Azure App Service logs. The Blazor app does the same for each outbound call in `ApiRequestLoggingHandler`. `Program.cs` in each app logs the environment at startup and the address when the host is listening. Connection strings, titles, descriptions, and note text are not written to the log.

Those messages go to stdout. Where you read them depends on how you started the app:

- `dotnet run` keeps the process in the foreground, so the same lines appear in that terminal.
- `npm run local:apps:all:start` starts each `dotnet run` in the background and redirects that process's stdout and stderr to a file. `scripts/local-apps.mjs` writes the API to `.local/apps/api.log` and the Blazor app to `.local/apps/web.log`. Follow both with:

```bash
tail -f .local/apps/api.log .local/apps/web.log
```

In Azure App Service, `Program.cs` calls `AddAzureWebAppDiagnostics()` when `WEBSITE_SITE_NAME` is set. `appsettings.json` sets `AzureAppServicesFile` and `AzureAppServicesBlob` to `Information` for the app categories, which is what makes those same lines show up in the platform log. In the portal, open the app, then **Monitoring** > **App Service logs**, turn **Application Logging (Filesystem)** on, and set the level to **Information**. **Log stream** then shows startup and each API call. The same files are under `/home/LogFiles`.
