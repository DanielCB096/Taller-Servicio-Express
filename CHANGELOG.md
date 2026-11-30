# Changelog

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
