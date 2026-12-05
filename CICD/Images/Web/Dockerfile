FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CaseMgmt.Contracts/CaseMgmt.Contracts.csproj src/CaseMgmt.Contracts/
COPY src/CaseMgmt.Web/CaseMgmt.Web.csproj src/CaseMgmt.Web/
RUN dotnet restore src/CaseMgmt.Web/CaseMgmt.Web.csproj
COPY src/CaseMgmt.Contracts/ src/CaseMgmt.Contracts/
COPY src/CaseMgmt.Web/ src/CaseMgmt.Web/
RUN dotnet publish src/CaseMgmt.Web/CaseMgmt.Web.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "CaseMgmt.Web.dll"]
