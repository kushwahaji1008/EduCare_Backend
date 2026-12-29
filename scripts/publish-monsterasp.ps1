<#
.SYNOPSIS
    Builds the EduCore React frontend and publishes EduCore.Api (with wwwroot SPA)
    ready for direct IIS upload to MonsterASP.NET — zero Docker required, zero secrets included.
#>
param(
    [string]$OutputDir = "$PSScriptRoot\..\..\publish\monsterasp"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Resolve-Path "$PSScriptRoot\..\.."
$FrontendDir = Join-Path $RepoRoot "frontend"
$ApiProject = Join-Path $RepoRoot "backend\EduCore.Api\EduCore.Api.csproj"
$ResolvedOutput = [System.IO.Path]::GetFullPath($OutputDir)

Write-Host "=== 1/4 Building React frontend (Vite production build) ==="
Push-Location $FrontendDir
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "Frontend build failed." }
} finally {
    Pop-Location
}

Write-Host "=== 2/4 Publishing EduCore.Api (Release, no Docker) ==="
if (Test-Path $ResolvedOutput) {
    Remove-Item -Recurse -Force $ResolvedOutput
}
dotnet publish $ApiProject -c Release -o $ResolvedOutput --no-self-contained
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Host "=== 3/4 Copying frontend/dist into wwwroot ==="
$WwwRoot = Join-Path $ResolvedOutput "wwwroot"
New-Item -ItemType Directory -Force -Path $WwwRoot | Out-Null
Copy-Item -Recurse -Force (Join-Path $FrontendDir "dist\*") $WwwRoot

Write-Host "=== 4/4 Verifying no .env or secret files were copied ==="
Get-ChildItem -Path $ResolvedOutput -Recurse -Filter "*.env*" | Remove-Item -Force -ErrorAction SilentlyContinue
if (-not (Test-Path (Join-Path $ResolvedOutput "web.config"))) {
    Copy-Item -Force (Join-Path $RepoRoot "backend\EduCore.Api\web.config") (Join-Path $ResolvedOutput "web.config")
}

Write-Host ""
Write-Host "MonsterASP.NET publish package ready at: $ResolvedOutput"
Write-Host "Next: configure env vars in MonsterASP.NET panel (see MONSTERASP_DEPLOY.md) and run --migrate once."
