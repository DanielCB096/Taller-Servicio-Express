param(
    [switch]$NoBrowser,
    [switch]$Rebuild
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "artifacts\publish\TallerService.exe"
$url = "http://127.0.0.1:5180"
$datos = Join-Path $root "datos"
$backups = Join-Path $datos "backups"

function Test-Health {
    try {
        Invoke-RestMethod "$url/api/health" -TimeoutSec 2 | Out-Null
        return $true
    }
    catch {
        return $false
    }
}

if (Test-Health) {
    Write-Host "Taller ya está corriendo en $url"
    if (-not $NoBrowser) { Start-Process $url }
    exit 0
}

if ($Rebuild -or -not (Test-Path $exe)) {
    Write-Host "Compilando la aplicación..."
    & (Join-Path $root "build.ps1")
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) {
        Write-Error "No se pudo compilar. Revisa los errores de arriba."
        exit 1
    }
}

New-Item -ItemType Directory -Force -Path $datos, $backups | Out-Null

$env:Taller__DatabasePath = Join-Path $datos "taller.db"
$env:Taller__BackupDirectory = $backups
$env:ASPNETCORE_ENVIRONMENT = "Production"

Write-Host "Iniciando Taller & Servicio Express..."
Write-Host "Datos de prueba: $datos"

$proceso = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -PassThru -WindowStyle Hidden

for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    if (Test-Health) { break }
    if ($proceso.HasExited) {
        Write-Error "El servidor terminó antes de arrancar. Código: $($proceso.ExitCode)"
        exit 1
    }
}

if (-not (Test-Health)) {
    Write-Error "El servidor no respondió en $url. Revisa si el puerto 5180 está ocupado."
    exit 1
}

Write-Host ""
Write-Host "Listo: $url"
Write-Host "Para detener: .\detener.ps1"
Write-Host "Datos de ejemplo: .\datos-demo.ps1"
Write-Host ""

if (-not $NoBrowser) { Start-Process $url }
