# MVP — alcance y reglas

**Versión:** 0.1.0
**Objetivo:** que un taller de celulares/electrónica controle órdenes, anticipos y
entregas desde el mostrador, sin nube y sin libreta.

## Flujo principal

1. Llega el cliente con un equipo.
2. Recepción: nombre, WhatsApp, equipo, accesorios, falla y precio estimado.
3. Se imprime un ticket con folio (`T-000001`).
4. El equipo avanza por estados; se registran abonos.
5. Al estar listo, se avisa por WhatsApp con saldo pendiente.
6. Al entregar, el saldo debe ser cero.

## Estados y transiciones

| Desde | Hacia permitido |
|---|---|
| `recibido` | `diagnostico`, `cancelado` |
| `diagnostico` | `esperando_refaccion`, `listo`, `cancelado` |
| `esperando_refaccion` | `diagnostico`, `listo`, `cancelado` |
| `listo` | `entregado`, `esperando_refaccion`, `cancelado` |
| `entregado` | terminal |
| `cancelado` | terminal |

Reglas:

- **Entregar exige saldo cero.**
- **Cancelar exige cero pagos registrados.** No hay devolución automática de
  anticipos en el MVP.
- Una orden entregada o cancelada no se edita.
- El total no puede quedar por debajo de lo ya cobrado.

## Dinero

- Todo se guarda y calcula en **centavos enteros** (`long` / `INTEGER`).
- El total inicial es el precio estimado; al diagnosticar se ajusta.
- El anticipo no puede superar el precio estimado.
- Los pagos no pueden superar el saldo.
- Tipos de pago: `anticipo`, `abono`, `liquidacion`.
- Métodos: `efectivo`, `transferencia`, `tarjeta`, `otro`.
- El corte diario suma pagos por método y muestra el saldo pendiente total.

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
- **Detalle:** editar diagnóstico/total, cambiar estado, cobrar, ticket y WhatsApp.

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
| GET | `/api/customers?q=` | clientes |
| GET | `/api/customers/{id}/orders` | historial |
| GET | `/api/summary?date=YYYY-MM-DD` | corte |
| POST/GET | `/api/backup` | crear/consultar copia |

Los errores de validación regresan `400 { "error": "..." }`; no encontrado, `404`.

## Persistencia

- SQLite con WAL, `busy_timeout=5000`, `synchronous=NORMAL` y una conexión por
  operación.
- Migración v1 crea clientes, órdenes, pagos y eventos.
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
