$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$dotnet = Join-Path $env:LOCALAPPDATA "dotnet10\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

Push-Location (Join-Path $root "TallerFront")
try {
    npm ci
    if ($LASTEXITCODE -ne 0) { throw "npm ci falló" }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "npm run build falló" }
}
finally {
    Pop-Location
}

& $dotnet test (Join-Path $root "TallerService.slnx") -c Release
if ($LASTEXITCODE -ne 0) { throw "Las pruebas fallaron" }

& $dotnet publish (Join-Path $root "TallerService\TallerService.csproj") -c Release -o (Join-Path $root "artifacts\publish")
if ($LASTEXITCODE -ne 0) { throw "publish falló" }

Write-Host "Listo: artifacts\publish\TallerService.exe"
