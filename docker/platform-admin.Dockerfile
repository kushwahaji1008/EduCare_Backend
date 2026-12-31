FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY backend/Directory.Versions.props /backend/Directory.Versions.props
COPY platform-admin/EduCare.PlatformAdmin/EduCare.PlatformAdmin.csproj /platform-admin/EduCare.PlatformAdmin/EduCare.PlatformAdmin.csproj
RUN dotnet restore /platform-admin/EduCare.PlatformAdmin/EduCare.PlatformAdmin.csproj
COPY platform-admin/EduCare.PlatformAdmin/ /platform-admin/EduCare.PlatformAdmin/
RUN dotnet publish /platform-admin/EduCare.PlatformAdmin/EduCare.PlatformAdmin.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app
RUN apk add --no-cache curl icu-libs
ENV ASPNETCORE_URLS=http://+:8081 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    HOME=/tmp
COPY --from=build --chown=1654:1654 /app/publish ./
USER 1654:1654
EXPOSE 8081
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -fsS http://localhost:8081/health/live || exit 1
ENTRYPOINT ["dotnet", "EduCare.PlatformAdmin.dll"]
