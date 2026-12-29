# EduCore R0 Migration & RLS Verification Helper (Windows PowerShell)
param(
    [string]$MigrationsConnection = $env:ConnectionStrings__Migrations
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($MigrationsConnection)) {
    throw "Set ConnectionStrings__Migrations (using educore_owner role) before running dev-migrate.ps1."
}

$env:ConnectionStrings__Migrations = $MigrationsConnection
Write-Host "Applying EF Core 10 FoundationDbContext migrations via EduCore.Api --migrate..."
dotnet run --project "backend/src/Host/EduCore.Api/EduCore.Api.csproj" --no-launch-profile -- --migrate
if ($LASTEXITCODE -ne 0) {
    throw "Migration failed with exit code $LASTEXITCODE."
}
Write-Host "Migrations completed. Run scripts/verify-rls.sql against your database to assert RLS posture."
