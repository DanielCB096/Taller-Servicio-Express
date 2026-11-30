$ErrorActionPreference = "Continue"
$conexion = Get-NetTCPConnection -LocalPort 5180 -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1

if ($conexion) {
    Stop-Process -Id $conexion.OwningProcess -Force -ErrorAction SilentlyContinue
    Write-Host "Taller detenido (PID $($conexion.OwningProcess))."
}
else {
    $proceso = Get-Process -Name "TallerService" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($proceso) {
        Stop-Process -Id $proceso.Id -Force -ErrorAction SilentlyContinue
        Write-Host "Taller detenido (PID $($proceso.Id))."
    }
    else {
        Write-Host "Taller no está corriendo."
    }
}
