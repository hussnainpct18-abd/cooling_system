# Worker image (scheduled weather fetch). Build from the REPO ROOT:
#   docker build -f src/StorageAlerts.Worker/Dockerfile -t storage-alerts-worker .

# ---------- 1) Build stage ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/StorageAlerts.Domain/StorageAlerts.Domain.csproj                 src/StorageAlerts.Domain/
COPY src/StorageAlerts.Application/StorageAlerts.Application.csproj       src/StorageAlerts.Application/
COPY src/StorageAlerts.Infrastructure/StorageAlerts.Infrastructure.csproj src/StorageAlerts.Infrastructure/
COPY src/StorageAlerts.Worker/StorageAlerts.Worker.csproj                 src/StorageAlerts.Worker/
RUN dotnet restore src/StorageAlerts.Worker/StorageAlerts.Worker.csproj

COPY src/ src/
RUN dotnet publish src/StorageAlerts.Worker/StorageAlerts.Worker.csproj -c Release -o /app/publish --no-restore

# ---------- 2) Runtime stage: plain .NET runtime (the worker has no web server) ----------
FROM mcr.microsoft.com/dotnet/runtime:11.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "StorageAlerts.Worker.dll"]
