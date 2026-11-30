$ErrorActionPreference = "Continue"
$url = "http://127.0.0.1:5180/api"

try {
    Invoke-RestMethod "$url/health" -TimeoutSec 2 | Out-Null
}
catch {
    Write-Error "Taller no está corriendo. Ejecuta primero .\iniciar.ps1"
    exit 1
}

Add-Type -AssemblyName System.Net.Http
$script:cliente = [System.Net.Http.HttpClient]::new()

function Post-Json($ruta, $objeto) {
    $json = $objeto | ConvertTo-Json -Depth 6 -Compress
    $contenido = [System.Net.Http.StringContent]::new($json, [System.Text.Encoding]::UTF8, "application/json")
    $respuesta = $script:cliente.PostAsync("$url$ruta", $contenido).Result
    $texto = $respuesta.Content.ReadAsStringAsync().Result
    if (-not $respuesta.IsSuccessStatusCode) {
        throw "Error $([int]$respuesta.StatusCode): $texto"
    }
    return ($texto | ConvertFrom-Json)
}

function Nueva-Orden($nombre, $telefono, $equipo, $falla, $estimado, $anticipo, $metodo, $cuota = 15000) {
    $metodoFinal = if ($anticipo -gt 0) { $metodo } else { $null }
    Post-Json "/orders" @{
        customerName = $nombre
        phone = $telefono
        device = $equipo
        accessories = "Cargador"
        issue = $falla
        estimateCents = $estimado
        promisedDate = (Get-Date).AddDays(3).ToString("yyyy-MM-dd")
        technician = "Luis"
        depositCents = $anticipo
        depositMethod = $metodoFinal
        diagnosisFeeCents = $cuota
    }
}

function Actualizar-Orden($id, $equipo, $falla, $diagnostico, $total) {
    $json = @{
        device = $equipo
        accessories = "Cargador"
        issue = $falla
        diagnosis = $diagnostico
        totalCents = $total
        promisedDate = (Get-Date).AddDays(3).ToString("yyyy-MM-dd")
        technician = "Luis"
    } | ConvertTo-Json -Depth 6 -Compress
    $contenido = [System.Net.Http.StringContent]::new($json, [System.Text.Encoding]::UTF8, "application/json")
    $respuesta = $script:cliente.PutAsync("$url/orders/$id", $contenido).Result
    $texto = $respuesta.Content.ReadAsStringAsync().Result
    if (-not $respuesta.IsSuccessStatusCode) { throw "Error $([int]$respuesta.StatusCode): $texto" }
    return ($texto | ConvertFrom-Json)
}

function Cambiar-Estado($id, $estado) {
    Post-Json "/orders/$id/status" @{ status = $estado; note = "" } | Out-Null
}

function Cobrar($id, $monto, $metodo) {
    Post-Json "/orders/$id/payments" @{ amountCents = $monto; method = $metodo } | Out-Null
}

$existentes = (Invoke-RestMethod "$url/orders").Count
if ($existentes -gt 0) {
    Write-Host "Ya hay $existentes órdenes. Se agregarán las de ejemplo."
}

$ana = Nueva-Orden "Ana López" "5511111111" "iPhone 13" "No enciende" 120000 40000 "efectivo"
$carlos = Nueva-Orden "Carlos Ruiz" "5522222222" "Laptop Lenovo" "No carga" 90000 30000 "transferencia"
$maria = Nueva-Orden "María Pérez" "5533333333" "Samsung A54" "Pantalla rota" 180000 0 "efectivo"
$luis = Nueva-Orden "Luis Hernández" "5544444444" "iPad 9" "Batería dura poco" 150000 50000 "tarjeta"
$sofia = Nueva-Orden "Sofía Ramírez" "5555555555" "Xiaomi Redmi" "No da imagen" 70000 70000 "efectivo"

Actualizar-Orden $carlos.summary.id "Laptop Lenovo" "No carga" "Cambio de disco" 120000 | Out-Null
Cambiar-Estado $maria.summary.id "diagnostico"
Cambiar-Estado $maria.summary.id "esperando_refaccion"
Cambiar-Estado $luis.summary.id "diagnostico"
Cambiar-Estado $luis.summary.id "listo"
Cobrar $luis.summary.id 50000 "efectivo"
Cambiar-Estado $sofia.summary.id "diagnostico"
Cambiar-Estado $sofia.summary.id "listo"
Cambiar-Estado $sofia.summary.id "entregado"

Write-Host ""
Write-Host "Datos de ejemplo creados:"
Write-Host "  $($ana.summary.folio)  Ana López       recibido (anticipo)"
Write-Host "  $($carlos.summary.folio)  Carlos Ruiz     esperando aprobación (subió el costo)"
Write-Host "  $($maria.summary.folio)  María Pérez     esperando refacción"
Write-Host "  $($luis.summary.folio)  Luis Hernández  listo, saldo pendiente"
Write-Host "  $($sofia.summary.folio)  Sofía Ramírez   entregado"
Write-Host ""
Write-Host "Abre http://127.0.0.1:5180 para probar."
