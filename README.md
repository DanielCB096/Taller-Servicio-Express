# Taller & Servicio Express

MVP para talleres de **reparación de celulares, cómputo y electrónica**:
órdenes con folio, tablero de estados, anticipos, liquidación, aviso por
WhatsApp y respaldo local.

- **Stack:** ASP.NET Core (.NET 10) + SQLite + React/Vite.
- **Offline / on-prem:** sin nube, sin cuentas y sin servicios externos.
- **Dinero:** centavos enteros.
- **Estado:** 0.4.1, MVP para piloto con licencia y reporte de salud compartidos; sin CFDI, inventario avanzado ni app móvil.

## Requisitos

- .NET SDK 10.
- Node.js 20+ (solo para compilar el frontend).

## Arranque rápido

```powershell
git clone --recurse-submodules https://github.com/DanielCB096/Taller-Servicio-Express.git
cd Taller-Servicio-Express
cd TallerFront
npm ci
npm run build
cd ..

dotnet run --project TallerService
```

Abre <http://127.0.0.1:5180>.

En esta PC, si `dotnet` no está en el PATH:

```powershell
& "$env:LOCALAPPDATA\dotnet10\dotnet.exe" run --project TallerService
```

## Pruebas manuales

Con la app ya compilada:

```powershell
.\iniciar.ps1        # arranca y abre el navegador
.\datos-demo.ps1     # crea 5 órdenes de ejemplo
.\detener.ps1        # detiene el servidor
.\reiniciar-datos.ps1
```

Los datos de prueba quedan en `.\datos` (ignorado por git), no en la carpeta
del usuario. Guía completa: [docs/pruebas-manuales.md](docs/pruebas-manuales.md).

### Desarrollo del frontend

Dos terminales:

```powershell
dotnet run --project TallerService
```

```powershell
cd TallerFront
npm run dev
```

Vite sirve en <http://127.0.0.1:5179> y manda `/api` al backend.

## Licencia

- Prueba de **30 días** desde el primer arranque; **nunca bloquea**.
- En **Ajustes → Licencia** se pega el contenido del archivo `.sml`.
- La licencia es perpetua; el soporte tiene su propia fecha y solo genera aviso.
- La llave pública vive en `TallerService/licencia-publica.pem`.
- La llave privada **no** está en el repositorio; vive en la máquina del proveedor.
- El núcleo compartido está en el submódulo `third_party/sistema-maestro-core`.

## Reporte de salud

- `datos/health.json` se escribe al arrancar, al respaldar y al importar licencia.
- Incluye producto, versión, esquema, licencia, último respaldo y avisos.
- `GET /api/health/report` lo actualiza y devuelve.
- Publica una copia en `%ProgramData%\SistemaMaestro\health\taller.json` para el panel del dueño.
- Es el contrato que usará el panel del dueño; no se envía solo.

## Datos y respaldos

- Base: `%LOCALAPPDATA%\TallerService\taller.db`.
- Copias: `%LOCALAPPDATA%\TallerService\backups\`.
- Se crea una copia al arrancar y desde **Corte** o **Ajustes**.
- Cada copia se verifica con `PRAGMA integrity_check` antes de darse por buena.
- La app escucha solo en `127.0.0.1`; no está pensada para exponerse a la red.

## Pruebas

```powershell
dotnet test TallerService.slnx -c Release
```

36 pruebas cubren folios, clientes, anticipos, transiciones, entrega con saldo,
sobrepago, cancelación con pagos, resumen diario, búsqueda, WhatsApp, ticket
escapado y respaldo íntegro.

## Funciones del MVP

1. Recepción con folio, cliente, equipo, accesorios y falla.
2. Tablero: recibido → diagnóstico → esperando refacción → listo → entregado.
3. Anticipos, abonos y liquidación con corte del día.
4. Aviso por WhatsApp con enlace `wa.me` (sin API de Meta).
5. Historial por cliente/equipo y respaldo local.
6. **Aprobación de cotización:** si el diagnóstico sube el costo, se pide aprobación por WhatsApp; si rechaza, paga solo el diagnóstico y se devuelve el excedente.

## Límites conocidos

- Un solo usuario/PC; sin roles ni login todavía.
- Sin sincronización entre dispositivos.
- Sin CFDI, inventario de refacciones, garantías legales ni app móvil.
- Sin instalador MSI; la licencia ya está integrada solo como aviso.
- La copia de arranque se acumula; falta política de retención.

## Documentación

- [Alcance y reglas del MVP](docs/mvp.md)
- [Plan de piloto](docs/piloto.md)
- [Aprobación de cotización por WhatsApp (propuesta)](docs/whatsapp-aprobacion.md)
- [Contexto para agentes](AGENTS.md)
