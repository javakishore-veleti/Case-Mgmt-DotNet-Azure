FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CaseMgmt.Contracts/CaseMgmt.Contracts.csproj src/CaseMgmt.Contracts/
COPY src/CaseMgmt.Api/CaseMgmt.Api.csproj src/CaseMgmt.Api/
RUN dotnet restore src/CaseMgmt.Api/CaseMgmt.Api.csproj
COPY src/CaseMgmt.Contracts/ src/CaseMgmt.Contracts/
COPY src/CaseMgmt.Api/ src/CaseMgmt.Api/
RUN dotnet publish src/CaseMgmt.Api/CaseMgmt.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER root
RUN mkdir -p /app/App_Data && chown -R $APP_UID:$APP_UID /app
USER $APP_UID
ENTRYPOINT ["dotnet", "CaseMgmt.Api.dll"]
