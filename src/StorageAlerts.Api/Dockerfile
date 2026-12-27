# API image. Build from the REPO ROOT:
#   docker build -f src/StorageAlerts.Api/Dockerfile -t storage-alerts-api .

# ---------- 1) Build stage: full .NET 10 SDK ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only the project files first, so "dotnet restore" is cached
# and only re-runs when a .csproj changes (not on every code change).
COPY Directory.Build.props ./
COPY src/StorageAlerts.Domain/StorageAlerts.Domain.csproj                 src/StorageAlerts.Domain/
COPY src/StorageAlerts.Application/StorageAlerts.Application.csproj       src/StorageAlerts.Application/
COPY src/StorageAlerts.Infrastructure/StorageAlerts.Infrastructure.csproj src/StorageAlerts.Infrastructure/
COPY src/StorageAlerts.Api/StorageAlerts.Api.csproj                       src/StorageAlerts.Api/
RUN dotnet restore src/StorageAlerts.Api/StorageAlerts.Api.csproj

# Now copy the real code and publish a Release build.
COPY src/ src/
RUN dotnet publish src/StorageAlerts.Api/StorageAlerts.Api.csproj -c Release -o /app/publish --no-restore

# ---------- 2) Runtime stage: small ASP.NET runtime only (no SDK, no source code) ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Run as the built-in non-root user, not as root.
USER $APP_UID
ENTRYPOINT ["dotnet", "StorageAlerts.Api.dll"]
