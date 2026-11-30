# MVP — alcance y reglas

**Versión:** 0.4.1
**Objetivo:** que un taller de celulares/electrónica controle órdenes, anticipos y
entregas desde el mostrador, sin nube y sin libreta.

## Flujo principal

1. Llega el cliente con un equipo.
2. Recepción: nombre, WhatsApp, equipo, accesorios, falla y precio estimado.
3. Se imprime un ticket con folio (`T-000001`).
4. El equipo avanza por estados; se registran abonos.
5. Si el diagnóstico eleva el costo, se pide aprobación por WhatsApp y se registra la respuesta.
6. Si el cliente rechaza, se cobra solo el diagnóstico y se devuelve el excedente del anticipo.
7. Al estar listo, se avisa por WhatsApp con saldo pendiente.
8. Al entregar, el saldo debe ser cero.

## Estados y transiciones

| Desde | Hacia permitido |
|---|---|
| `recibido` | `diagnostico`, `cancelado` |
| `diagnostico` | `esperando_refaccion`, `listo`, `cancelado`; pasa a `esperando_aprobacion` si el total supera el estimado |
| `esperando_aprobacion` | `diagnostico` (aprobada), `rechazado` (rechazada) |
| `esperando_refaccion` | `diagnostico`, `listo`, `cancelado` |
| `listo` | `entregado`, `esperando_refaccion`, `cancelado` |
| `rechazado` | `entregado` (solo con saldo cero) |
| `entregado` | terminal |
| `cancelado` | terminal |

Reglas:

- **Reparar exige aprobación vigente** si el total supera el estimado; si no, se
  bloquea el paso a reparación o listo.
- **Entregar exige saldo cero.**
- **Cancelar exige cero pagos registrados.**
- Una orden entregada, cancelada o rechazada no se edita.
- El total no puede quedar por debajo de lo ya cobrado.
- Cambiar el total después de aprobar crea una versión nueva; si sigue superando
  el estimado, se vuelve a pedir aprobación.

## Dinero

- Todo se guarda y calcula en **centavos enteros** (`long` / `INTEGER`).
- El total inicial es el precio estimado; al diagnosticar se ajusta.
- El anticipo no puede superar el precio estimado.
- Los pagos no pueden superar el saldo.
- Tipos de pago: `anticipo`, `abono`, `liquidacion`.
- Métodos: `efectivo`, `transferencia`, `tarjeta`, `otro`.
- **Cuota de diagnóstico** configurable en recepción; se cobra solo si el cliente
  rechaza y se absorbe si repara.
- **Devoluciones** en tabla propia (`refunds`); `pagado neto = pagos − devoluciones`.
- El corte diario resta devoluciones y muestra el saldo pendiente total.

## Salud

- `health.json` junto a la base con producto, versión, esquema, licencia, último respaldo y avisos.
- Se escribe al arrancar, al crear respaldo y al importar licencia.
- `GET /api/health/report` lo regenera y devuelve.
- Copia publicada en `%ProgramData%\SistemaMaestro\health\taller.json`.

## Licencia

- Prueba de 30 días desde el primer arranque; solo avisa, no bloquea.
- La licencia es perpetual; el soporte tiene fecha y solo genera aviso.
- El archivo `.sml` se importa pegando su contenido en Ajustes.
- Compatible con licencias POSale existentes.
- Llave pública en `TallerService/licencia-publica.pem`; privada fuera del repo.

## Clientes y folios

- Un cliente se identifica por sus dígitos telefónicos; si repite, se reutiliza.
- Teléfono: 10–15 dígitos.
- Folio: `T-` + id con seis dígitos.
- Búsqueda por folio, nombre, teléfono o equipo.

## Interfaz

- **Tablero:** columnas por estado; entregados de los últimos 7 días.
- **Órdenes:** búsqueda y filtro.
- **Clientes:** historial y saldo pendiente.
- **Corte:** recibidas, entregadas, cobrado, pendiente y desglose por método.
- **Ajustes:** ruta de datos, copia manual y última copia.
- **Detalle:** editar diagnóstico/total, pedir aprobación, registrar respuesta,
  cobrar, devolver, ticket y WhatsApp.
- **Aprobación pendiente:** comparativo precio anterior/nuevo, cuota de
  diagnóstico y botones para enviar y registrar la respuesta.

## API

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/health` | versión, base, copia reciente |
| GET | `/api/board` | tablero |
| GET | `/api/orders?q=&status=` | búsqueda |
| GET | `/api/orders/{id}` | detalle |
| POST | `/api/orders` | crear |
| PUT | `/api/orders/{id}` | editar diagnóstico/total |
| POST | `/api/orders/{id}/status` | cambiar estado |
| POST | `/api/orders/{id}/payments` | cobrar |
| GET | `/api/orders/{id}/ticket` | ticket HTML 80 mm |
| GET | `/api/orders/{id}/whatsapp` | texto y enlace `wa.me` |
| POST | `/api/orders/{id}/quote/sent` | registrar cotización enviada |
| POST | `/api/orders/{id}/decision` | aprobar o rechazar cotización |
| GET | `/api/customers?q=` | clientes |
| GET | `/api/customers/{id}/orders` | historial |
| GET | `/api/summary?date=YYYY-MM-DD` | corte |
| POST/GET | `/api/backup` | crear/consultar copia |

Los errores de validación regresan `400 { "error": "..." }`; no encontrado, `404`.

## Persistencia

- SQLite con WAL, `busy_timeout=5000`, `synchronous=NORMAL` y una conexión por
  operación.
- Migración v1 crea clientes, órdenes, pagos y eventos.
- Migración v2 agrega cuota de diagnóstico, versiones de cotización y devoluciones.
- Escrituras múltiples usan `BEGIN IMMEDIATE` y `ROLLBACK` ante error.
- El respaldo usa `BackupDatabase` de SQLite, no copia de archivo con WAL abierto.
- Cada copia se verifica con `PRAGMA integrity_check`.

## Fuera de alcance

- CFDI, contabilidad, nómina.
- Inventario de refacciones/proveedores.
- WhatsApp Business API o bots.
- App móvil, GPS o portal para clientes.
- Multiusuario, roles, sucursales o sincronización.
- Garantías con validez legal.
