
# Multi-stage .NET 10 API Dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build

WORKDIR /src

# Solution and build configuration
COPY versions.json /versions.json
COPY backend/global.json backend/Directory.Build.props backend/Directory.Versions.props backend/Directory.Build.targets backend/Directory.Packages.props backend/EduCare.sln ./

# Shared projects
COPY backend/BuildingBlocks/ BuildingBlocks/
COPY backend/Modules/ Modules/
COPY backend/Host/ Host/

# API is now in backend root
COPY backend/EduCare.Api/ EduCare.Api/

# Restore
RUN dotnet restore EduCare.Api/EduCare.Api.csproj

# Publish (copy repo .editorconfig so migration CA1861 rules match local builds without invalidating restore cache)
COPY .editorconfig ./
RUN dotnet publish EduCare.Api/EduCare.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime

WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0 \
    ASPNETCORE_HTTP_PORTS=8080

RUN apk add --no-cache curl icu-libs

COPY --from=build --chown=1654:1654 /app/publish ./

USER 1654:1654

EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "EduCare.Api.dll"]
