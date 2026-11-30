# AGENTS — Taller & Servicio Express

Contexto para cualquier agente o persona que toque este repositorio.

## Qué es

MVP para talleres de reparación de celulares/cómputo/electrónica: órdenes,
estados, anticipos, liquidación, aviso por WhatsApp y respaldo local.

## Stack

- .NET 10, ASP.NET Core, SQLite (`Microsoft.Data.Sqlite`), ADO.NET directo.
- React 19 + Vite.
- xUnit.

## Comandos

```powershell
# pruebas
dotnet test TallerService.slnx -c Release

# backend
dotnet run --project TallerService

# frontend (compila a TallerService/wwwroot)
cd TallerFront
npm ci
npm run build

# todo junto
./build.ps1
```

En esta PC el SDK puede estar en `%LOCALAPPDATA%\dotnet10\dotnet.exe`.

## Submódulo

`third_party/sistema-maestro-core` es un submódulo de Git. Clona con
`--recurse-submodules` o ejecuta `git submodule update --init --recursive`.
La licencia usa `SistemaMaestro.Core`; no se copia código del núcleo.

## Estructura

- `TallerService/Data/Database.cs`: conexión, WAL, migración, respaldo.
- `TallerService/Services/OrderService.cs`: reglas de órdenes y pagos.
- `TallerService/Services/BackupService.cs`: copia + `integrity_check`.
- `TallerService/Services/TicketService.cs`: ticket HTML 80 mm.
- `TallerService/Api/ApiEndpoints.cs`: API.
- `TallerFront/src/App.jsx`: interfaz.
- `TallerService.Tests/OrderServiceTests.cs`: 17 pruebas.

## Reglas que no se rompen

1. **Dinero en centavos enteros.** Nunca `double`/`float`.
2. **Entregar exige saldo cero.**
3. **Cancelar exige cero pagos**; el rechazo de cotización sí genera devolución automática del excedente.
4. **No sobrepagar** ni dejar total por debajo de lo cobrado.
5. **Aprobar exige versión de cotización vigente**; no se repara sin aprobación si el total supera el estimado.
6. **Una conexión por operación**, SQL parametrizado.
7. **Escrituras múltiples con `BEGIN IMMEDIATE`** y rollback.
8. **Migraciones nuevas se agregan**, no se edita la v1 ya publicada.
9. **No copiar la base con WAL abierto**; usar `BackupDatabase`.
10. **La app escucha solo en 127.0.0.1.** No exponerla a la red sin auth.
11. **Sin CFDI, inventario avanzado, WhatsApp API ni app móvil** en el MVP.

## Antes de cambiar

- Leer `docs/mvp.md`.
- Escribir la prueba que reproduce el cambio.
- Ejecutar la suite completa.
- Actualizar `docs/mvp.md` si cambia una regla.
- Registrar decisiones estructurales en un ADR del catálogo SistemaMaestro.

## Estado

- MVP funcional 0.4.0, 36 pruebas verdes, licencia y reporte de salud compartidos.
- Pendiente: instalador MSI, licencia, login/roles, retención de respaldos,
  probar en taller real.
- Skill disponible en `.opencode/skills/preguntar-a-las-ias` para debates
  multi-modelo.
