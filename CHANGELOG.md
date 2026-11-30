# Changelog

## 0.4.1 — 2026-11-30

- Publica `health.json` en `%ProgramData%\SistemaMaestro\health\taller.json` para el panel del dueño.
- Núcleo actualizado a 0.4.0 (reglas de semáforo y publicación); 36 pruebas.


## 0.4.0 — 2026-11-30

- Reporte `health.json` con producto, versión, esquema, licencia, último respaldo y avisos.
- Se escribe al arrancar, al respaldar y al importar licencia; `GET /api/health/report`.
- Núcleo actualizado a 0.3.0; 36 pruebas.


## 0.3.0 — 2026-11-30

- Integra `SistemaMaestro.Core` como submódulo para licencias offline.
- Prueba de 30 días, aviso de soporte y licencia inválida sin bloquear.
- Ajustes permite pegar una licencia `.sml`; banner cuando hay aviso.
- Llave pública en `TallerService/licencia-publica.pem`; privada fuera del repo.
- 34 pruebas y CI con submódulos.


## 0.2.0 — 2026-11-30

- Aprobación de cotización por WhatsApp cuando el total supera el estimado.
- Estados `esperando_aprobacion` y `rechazado`.
- Versiones de cotización con envío, decisión, canal, fecha, texto y evidencia opcional.
- Cuota de diagnóstico configurable, impresa en el ticket.
- Rechazo con total = cuota y devolución del anticipo excedente en tabla `refunds`.
- Corte neto de devoluciones; bloqueo de reparación sin aprobación y de entrega con saldo.
- Migración v2 y 27 pruebas.


## Propuesto — aprobación de cotización por WhatsApp

- Si el total supera el estimado, la orden se bloquea en `esperando_aprobacion`.
- El cliente aprueba o rechaza; si rechaza, paga solo la cuota de diagnóstico y se devuelve el excedente del anticipo.
- Sin API de WhatsApp: `wa.me`, registro de envío y evidencia textual.
- Diseño en `docs/whatsapp-aprobacion.md`.


## 0.1.0 — 2026-11-30

- Backend ASP.NET Core + SQLite con órdenes, clientes, pagos y eventos.
- Estados: recibido, diagnóstico, esperando refacción, listo y entregado.
- Anticipos, abonos y liquidación; entrega solo con saldo cero.
- Ticket HTML de 80 mm y aviso por WhatsApp con `wa.me`.
- Búsqueda por folio, cliente, teléfono y equipo; corte diario.
- Respaldo con `BackupDatabase` y verificación `integrity_check`.
- Interfaz React con tablero, órdenes, clientes, corte y ajustes.
- 17 pruebas de backend y CI para backend/frontend.
