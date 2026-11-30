param([switch]$Force)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$datos = Join-Path $root "datos"

if (-not (Test-Path $datos)) {
    Write-Host "No hay datos de prueba en $datos."
    exit 0
}

if (-not $Force) {
    $respuesta = Read-Host "Esto borra TODAS las órdenes y respaldos de prueba en .\datos. ¿Continuar? (s/N)"
    if ($respuesta -notin @("s", "S", "si", "sí", "SI")) {
        Write-Host "Cancelado."
        exit 0
    }
}

& (Join-Path $root "detener.ps1")
Start-Sleep -Seconds 1

try {
    Remove-Item $datos -Recurse -Force
    Write-Host "Datos de prueba eliminados. Ejecuta .\iniciar.ps1 para empezar de cero."
}
catch {
    Write-Error "No se pudieron borrar los datos: $($_.Exception.Message)"
    exit 1
}
