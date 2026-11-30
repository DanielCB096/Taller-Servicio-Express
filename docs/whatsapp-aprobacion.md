# Aprobación de cotización por WhatsApp — diseño acordado

**Fecha:** 2026-11-30
**Estado:** propuesta cerrada con tres IAs; pendiente de aprobación para implementar.
**Base:** Taller & Servicio Express 0.1.0.
**Origen:** caso real: al diagnosticar, la reparación cuesta más que la cotización inicial y el cliente debe decidir si repara o solo paga el diagnóstico.

## Veredicto de las IAs

Las tres coincidieron en la segunda ronda: **construir ahora, pero solo el núcleo
de recotización y aprobación**. Recordatorios, API de WhatsApp y automatización
quedan para después del piloto.

| Tema | ChatGPT | Claude | Gemini | Decisión |
|---|---|---|---|---|
| Cuándo | Ahora | Ahora | Ahora | **Ahora, alcance mínimo** |
| Cuota de diagnóstico | Siempre | Solo al rechazar | Solo al rechazar | **Solo al rechazar**, avisada en recepción |
| Estados nuevos | `esperando_aprobacion` | `esperando_decision`, `rechazado` | `esperando_aprobacion`, `rechazado` | **`esperando_aprobacion` + `rechazado`** |
| Devolución | Tabla | Movimiento de caja | Pago negativo | **Tabla `refunds`** (pagos intactos) |
| Evidencia | Texto + metadatos | Texto + captura opcional | Texto + captura opcional | **Texto + canal + fecha + usuario**; captura opcional |
| Cotización versionada | Obligatoria | Obligatoria | No | **Obligatoria y mínima** |

## Máquina de estados

Estados actuales: `recibido`, `diagnostico`, `esperando_refaccion`, `listo`,
`entregado`.

Nuevos: **`esperando_aprobacion`** y **`rechazado`**.

```text
recibido → diagnostico
diagnostico → esperando_aprobacion     (total nuevo > estimado inicial)
diagnostico → esperando_refaccion      (total ≤ estimado, o cotización vigente aprobada)
diagnostico → listo                    (reparación simple sin refacción)
esperando_aprobacion → diagnostico     (cliente aprueba; se registra la decisión)
esperando_aprobacion → rechazado       (cliente rechaza; total = cuota de diagnóstico)
esperando_refaccion → listo
listo → entregado
rechazado → entregado                  (solo con saldo neto = 0)
```

Reglas:

- **Aprobada no es un estado:** es un registro sobre la versión vigente de la
  cotización. Al aprobar, la orden vuelve a `diagnostico` y sigue el flujo normal.
- **Reparar exige aprobación vigente** si el total supera el estimado inicial.
- **Entregar exige saldo neto cero**, también en `rechazado`.
- **Cambiar el total después de aprobar** crea una versión nueva. Si el nuevo
  total sigue superando el estimado, regresa a `esperando_aprobacion`.
- En `esperando_aprobacion` no se puede pasar a reparación ni editar el total sin
  crear versión nueva.

## Flujo operativo

### 1. Recepción

- Se captura la **cuota de diagnóstico** (configurable, por defecto $150).
- Se imprime en el ticket: “Si no autoriza la reparación, se cobra únicamente el
  diagnóstico de $X”.
- Sin ese aviso previo, no se debe cobrar la cuota.

### 2. Diagnóstico y recotización

El técnico guarda diagnóstico y total. Si `total > estimado`:

- La orden pasa a **Esperando aprobación**.
- Se genera un mensaje con:
  - falla/diagnóstico,
  - precio anterior y nuevo,
  - cuota de diagnóstico si rechaza,
  - instrucción: “Responde SÍ para autorizar o NO para rechazar”.
- Al pulsar “Enviar por WhatsApp” se abre `wa.me` y se registra:
  - versión, monto, texto exacto, fecha/hora y quién lo envió.

### 3. Respuesta del cliente

El mostrador registra la decisión en un modal:

- **Aprueba / Rechaza**.
- Canal: WhatsApp, llamada o presencial.
- Fecha y hora reales de la respuesta (no solo de captura).
- Texto de la respuesta (obligatorio).
- Captura opcional (Ctrl+V o archivo).
- Quién capturó.

Si aprueba: vuelve a `diagnostico`, con la versión marcada como aprobada.
Si rechaza:

- El total se ajusta a la **cuota de diagnóstico**.
- Si el anticipo supera la cuota, se registra una **devolución** por la diferencia.
- Pasa a `rechazado`; se avisa que puede recoger el equipo sin reparar.
- Se cobra la cuota (o se usa el anticipo) y se entrega.

## Dinero y devoluciones

- `paid_net = suma(pagos) − suma(devoluciones)`.
- `saldo = total − paid_net`.
- La devolución va a una tabla propia (`refunds`), **no** como pago negativo.
  Los pagos originales no se alteran y el corte resta las devoluciones.
- El corte del día muestra pagos por método menos devoluciones.
- Si el anticipo es menor a la cuota, el saldo pendiente es la diferencia.
- Si es mayor, la devolución deja el saldo en cero.

## Modelo de datos propuesto (migración v2)

```text
orders
  + diagnosis_fee_cents INTEGER NOT NULL DEFAULT 0

quote_versions
  id, order_id, version, total_cents, diagnosis_fee_cents,
  diagnosis_text, sent_text, sent_at,
  decision ('pendiente'|'aprobada'|'rechazada'),
  decided_at, channel, response_text, evidence_path, captured_by,
  created_at

refunds
  id, order_id, amount_cents, method, note, created_at
```

- Cada cambio de total crea una versión nueva; la aprobación se liga a la versión.
- `evidence_path` es relativo a `datos/evidencias/{orden}/`.
- La bitácora existente (`order_events`) registra envíos, decisiones y devoluciones.

## MVP — 5 funciones

1. Cuota de diagnóstico en recepción y ticket.
2. Gate automático: total > estimado → `esperando_aprobacion`.
3. Mensaje de WhatsApp con comparativo y registro de envío.
4. Modal de decisión con canal, fecha real, texto y captura opcional.
5. Rechazo con total = cuota, devolución del excedente y bloqueo de entrega con saldo.

### No construir

- WhatsApp Business API, bots, webhooks o lectura automática de respuestas.
- Recordatorios automáticos o estado “sin respuesta”.
- Cotización por partidas/catálogo de refacciones.
- Bandeja de chat o historial de conversación.
- Firma digital, portal del cliente o notificaciones push.
- Roles finos o multiusuario.

## Métrica

- **≥90 %** de las órdenes con incremento de precio registran decisión antes de
  reparar.
- Captura de la decisión en **<60 segundos**.
- **Cero disputas** por cobros sin aprobación documentada.

**Cancelación:** tras 4 semanas de piloto y al menos 10 casos, si menos del 70 %
se registra en la app o la captura tarda más de 2 minutos, se simplifica a
“monto aprobado + nota” o se retira el bloqueo.

## Riesgos y notas legales

- No es asesoría legal. Validar con un abogado el texto de la cuota y del ticket.
- En México, el presupuesto debe aceptarse antes de cobrar trabajos adicionales;
  una captura es evidencia útil, no equivalente a una firma.
- Confirmar que quien responde es el titular del número registrado.
- Proteger teléfono, mensajes y capturas; incluir aviso de privacidad simple.
- Definir plazo de resguardo para equipos abandonados.

## Plan de implementación (si se aprueba)

1. Migración v2 y pruebas de esquema.
2. Servicio de cotizaciones, decisiones y devoluciones.
3. Endpoints de cotización, envío y decisión.
4. UI: cuota en recepción, panel de aprobación, modal de decisión, devolución.
5. Ticket con la leyenda de cuota.
6. Pruebas: gate, aprobación, rechazo, devolución, bloqueos, corte neto.
7. Actualizar `docs/mvp.md` y `docs/pruebas-manuales.md`.

**Esfuerzo estimado:** 2–3 días de desarrollo y pruebas.
