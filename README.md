# Case Management

![Case Management](docs/banner.jpg)

[![CI](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/ci.yaml/badge.svg)](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/ci.yaml)
[![Setup ACR](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-001-Setup-ACR.yaml/badge.svg)](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-001-Setup-ACR.yaml)
[![Push images](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-002-Setup-DockerImages-ACR-PUSH.yaml/badge.svg)](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-002-Setup-DockerImages-ACR-PUSH.yaml)
[![Setup App Services](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-003-Setup-AppServices.yaml/badge.svg)](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-003-Setup-AppServices.yaml)
[![Deploy containers](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-004-Setup-Deploy-Containers-AppService.yaml/badge.svg)](https://github.com/javakishore-veleti/Case-Mgmt-DotNet-Azure/actions/workflows/Azure-004-Setup-Deploy-Containers-AppService.yaml)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0)
[![License](https://img.shields.io/badge/license-Apache%202.0-blue)](LICENSE)

## What it does

Staff keep a case queue. They open a case, assign an owner, set the status and priority, and add notes on that same case. The home page counts cases by status. The queue lists the newest activity first and can be filtered by status or priority. Opening a case shows the description, the current assignment, and the notes.

The Blazor app is the only screen people use. It calls the API over HTTP. The two apps do not reference each other.

## How it is built

The solution file is at the repository root. Each application is its own project under `src`, so the API and the Blazor UI can be published to separate Azure App Services.

```text
CaseMgmt.sln
src/
  CaseMgmt.Api/          ASP.NET Core Web API
  CaseMgmt.Web/          Blazor Web App (Interactive Server)
  CaseMgmt.Contracts/    Shared request and response types
```

Both apps are .NET 10. The API uses ASP.NET Core and EF Core. The UI is a Blazor Web App with Interactive Server. They share `CaseMgmt.Contracts`, so a case looks the same on both sides. Development stores cases in a SQLite file. Beta and Production use Azure SQL through the `CaseDb` connection string.

GitHub Actions builds a Linux container for each app, pushes `casemgmt-api` and `casemgmt-web` to Azure Container Registry, and deploys those images to separate App Services. Sign-in uses OpenID Connect. Each app listens on port 8080 and exposes `/health`.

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
| Variable | `ACR_LOGIN_SERVER` | ACR publish. This registry is `casemgmtkishore.azurecr.io` |
| Variable | `AZURE_RESOURCE_GROUP` | App Service deploy |
| Variable | `API_APP_NAME` | App Service deploy |
| Variable | `WEB_APP_NAME` | App Service deploy |

The Azure identity is a federated credential for this repository. It needs `AcrPush` on the registry. Each App Service uses a managed identity with `AcrPull` on that registry.

### How the registry and GitHub sign-in were created

Azure CLI was already installed and already signed in. No client secret was created, and none of the identifier values are written in this file. They are stored only as GitHub Actions secrets.

On the Pay-As-You-Go subscription chosen for this project:

1. Create the resource group `rg-casemgmt` in East US.
2. Create a Basic registry named `casemgmtkishore` (`casemgmtkishore.azurecr.io`) with the admin user disabled.
3. Create the Entra app `Case-Mgmt-DotNet-Azure-github` and its service principal.
4. Add a federated credential for each GitHub Environment (`Development`, `Beta`, and `Production`). The issuer is `https://token.actions.githubusercontent.com` and the audience is `api://AzureADTokenExchange`. GitHub sends the subject with the owner id and repository id, `repo:javakishore-veleti@6062900/Case-Mgmt-DotNet-Azure@1484130192:environment:<Environment>`. A second credential keeps the name-only subject `repo:javakishore-veleti/Case-Mgmt-DotNet-Azure:environment:<Environment>`.
5. Grant that service principal `AcrPush` and `AcrDelete` on the registry, and `Contributor` on `rg-casemgmt`, so the push, image-delete, and registry-delete workflows can run.
6. Store `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, and `AZURE_SUBSCRIPTION_ID` as repository secrets and as secrets on each of those three GitHub Environments.
7. Store `ACR_NAME` and `ACR_LOGIN_SERVER` as repository variables and as variables on those same environments.

```bash
az group create --name rg-casemgmt --location eastus
az acr create --name casemgmtkishore --resource-group rg-casemgmt --sku Basic --admin-enabled false
az ad app create --display-name Case-Mgmt-DotNet-Azure-github
az ad sp create --id <application-id>
az ad app federated-credential create --id <application-id> --parameters <credential-json>
az role assignment create --role AcrPush --scope <registry-resource-id>
gh secret set AZURE_CLIENT_ID
gh secret set AZURE_TENANT_ID
gh secret set AZURE_SUBSCRIPTION_ID
gh variable set ACR_NAME --body casemgmtkishore
gh variable set ACR_LOGIN_SERVER --body casemgmtkishore.azurecr.io
```

The `<application-id>`, tenant id, and subscription id are the secret values. Pass them to `gh secret set` from the shell, and do not commit them.

To build the images, open **Actions**, choose **Azure-002-Setup-DockerImages-ACR-PUSH**, click **Run workflow**, and select `Development`, `Beta`, or `Production`. The run summary lists the pushed image names. Each image gets two tags: `development` for the latest Development build, and `development-20261205-e755d01` for that exact build (environment, UTC date, and the first 7 characters of the commit). Beta and Production use `beta` and `production` the same way. The other Azure workflows are also manual. **Azure-001-Setup-ACR** creates the shared Basic registry `casemgmtkishore` in `rg-casemgmt` when it is missing. Basic is about $5 per month. **Azure-003-Setup-AppServices** creates that environment's Linux B1 plan and the API and Blazor apps. One B1 plan is about $13 per month, and the plan region defaults to West US 2. GitHub cannot fill a dropdown from the registry before the run starts, so the image destroy and App Service deploy workflows sign in and read that environment's tags, newest first. A tag is included when its name is the environment, such as `development`, or starts with that name and a hyphen, such as `development-20261205-7c0616f`. The image workflow has one Action dropdown: list images, destroy the newest image, or destroy every image for the selected environment. It does not ask for a separate confirmation, and it does not remove another environment's tags. If the registry is already gone, that run says so and finishes successfully. Running **Azure-003-AppServices-Destroy** removes that environment's API and Blazor App Services. Beta and Production have no App Services configured, so those runs say there is nothing to delete and finish successfully. Running **Azure-001-Destroy-ACR** removes the one shared registry. The environment on the registry workflow only chooses the GitHub sign-in. If that registry is already gone, the run says it was not found and finishes successfully.

| Workflow | When it runs | What it does |
| --- | --- | --- |
| `.github/workflows/ci.yaml` | Push to `main`, `develop`, or `feature/**`, a pull request, or a manual rerun | Builds the solution. No environment is selected. |
| `Azure-001-Setup-ACR` | Manual. The environment only chooses the GitHub sign-in | Creates the shared Basic registry `casemgmtkishore` when it is missing. |
| `Azure-001-Destroy-ACR` | Manual, with an environment dropdown | Deletes the container registry. A missing registry is reported and the run still succeeds. |
| `Azure-002-Setup-DockerImages-ACR-PUSH` | Manual, with an environment dropdown | Builds the Docker images and pushes `casemgmt-api` and `casemgmt-web`. |
| `Azure-002-Destroy-DockerImages` | Manual, with an environment dropdown | Reads that environment's tags from the registry, newest first, then lists them or deletes the newest image or all of that environment's images. A missing registry is reported and the run still succeeds. |
| `Azure-003-Setup-AppServices` | Manual, with an environment dropdown | Creates that environment's Linux B1 plan and the API and Blazor App Services. |
| `Azure-003-AppServices-Destroy` | Manual, with an environment dropdown | Deletes the API and Blazor App Services named by that environment. An environment with no apps configured is reported and the run still succeeds. |
| `Azure-004-Setup-Deploy-Containers-AppService` | Manual, with an environment dropdown | Deploys the newest API and Blazor images for that environment. The image names come from the registry. |
| `Azure-004-Destroy-Deploy-Containers-AppService` | Manual, with an environment dropdown | Stops the API and Blazor apps for that environment. The apps remain. A missing app is reported and the run still succeeds. |

The publish run lists the image names in its summary. **Azure-004-Setup-Deploy-Containers-AppService** reads the same registry and deploys the newest image for the environment you select. It sets `ASPNETCORE_ENVIRONMENT` to that environment and `WEBSITES_PORT` to `8080`. **Azure-004-Destroy-Deploy-Containers-AppService** stops those two apps and leaves the App Services in place. It does not change the connection string or the API address. Set those on the App Service. On the API app, set:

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
