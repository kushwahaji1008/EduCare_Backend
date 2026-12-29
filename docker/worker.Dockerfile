# Multi-stage non-root .NET 10 Background Worker (SEC-OPS-002)
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build

WORKDIR /src

# Build configuration (context is repo root)
COPY backend/global.json backend/Directory.Build.props backend/Directory.Build.targets backend/Directory.Packages.props backend/EduCore.sln ./

# Shared projects & modules
COPY backend/BuildingBlocks/ BuildingBlocks/
COPY backend/Modules/ Modules/
COPY backend/Host/ Host/

# Worker project
COPY backend/Workers/EduCore.Worker/ Workers/EduCore.Worker/

# Restore
RUN dotnet restore Workers/EduCore.Worker/EduCore.Worker.csproj

# Publish
RUN dotnet publish Workers/EduCore.Worker/EduCore.Worker.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# Runtime (aspnet base required because HostComposition references ASP.NET Core module assemblies)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime

WORKDIR /app

ENV DOTNET_EnableDiagnostics=0

RUN apk add --no-cache icu-libs

COPY --from=build --chown=1654:1654 /app/publish ./

USER 1654:1654

ENTRYPOINT ["dotnet", "EduCore.Worker.dll"]
