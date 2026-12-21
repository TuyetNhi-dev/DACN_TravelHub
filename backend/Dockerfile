# API image for the online demo (docs/setup/deploy.md). Build from backend/: docker build -t saihanh-api .
# Every setting comes from environment variables (Database__Host, Proxy__SharedKey, ...); nothing secret is baked in.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first so a code-only change reuses the cached packages layer.
COPY Directory.Build.props ./
COPY src/TravelHub.Api/TravelHub.Api.csproj src/TravelHub.Api/
RUN dotnet restore src/TravelHub.Api/TravelHub.Api.csproj
COPY src/ src/
RUN dotnet publish src/TravelHub.Api/TravelHub.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
# Non-root user that ships with the .NET images (APP_UID = 1654).
USER $APP_UID
ENTRYPOINT ["dotnet", "TravelHub.Api.dll"]
