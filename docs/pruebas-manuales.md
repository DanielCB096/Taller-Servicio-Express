# Pruebas manuales

Todo queda en `C:\proyectos\taller\datos` para que puedas borrarlo sin tocar
otros datos de la PC.

## Arrancar

```powershell
cd C:\proyectos\taller
.\iniciar.ps1
```

- Compila si falta `artifacts\publish`.
- Inicia en <http://127.0.0.1:5180>.
- Abre el navegador.
- Si quieres recompilar: `.\iniciar.ps1 -Rebuild`.
- Para no abrir el navegador: `.\iniciar.ps1 -NoBrowser`.

## Datos de ejemplo

Con la app corriendo:

```powershell
.\datos-demo.ps1
```

Crea 5 órdenes: una recibida con anticipo, una en diagnóstico, una esperando
refacción, una lista con saldo y una entregada.

## Detener y reiniciar

```powershell
.\detener.ps1
.\reiniciar-datos.ps1
```

`reiniciar-datos.ps1` pide confirmación y borra `.\datos`. Para saltar la
confirmación: `.\reiniciar-datos.ps1 -Force`.

## Casos de prueba

Marca cada uno. Si algo falla, anota pasos, esperado, obtenido y una captura.

### Recepción

- [ ] **Alta simple:** Nueva orden con nombre, WhatsApp, equipo y falla, sin anticipo.
  - Esperado: aparece en el tablero en **Recibido**, folio `T-00000N`, total = estimado.
- [ ] **Anticipo:** alta con anticipo de $300 sobre $850.
  - Esperado: pagado $300, saldo $550, método registrado.
- [ ] **Teléfono inválido:** escribe `123`.
  - Esperado: error “El teléfono debe tener entre 10 y 15 dígitos”.
- [ ] **Anticipo mayor:** anticipo $1,000 sobre estimado $500.
  - Esperado: error de anticipo.
- [ ] **Fecha pasada:** fecha promesa anterior a hoy.
  - Esperado: error de fecha.

### Flujo y pagos

- [ ] **Avanzar estados:** Recibido → Diagnóstico → Esperando refacción → Listo.
  - Esperado: el historial registra cada cambio y el tablero mueve la tarjeta.
- [ ] **Entregar con saldo:** pasa a Listo con saldo pendiente y pulsa Entregado.
  - Esperado: error “Falta cobrar $X antes de entregar”.
- [ ] **Pago exacto:** cobra el saldo restante.
  - Esperado: tipo `liquidacion`, saldo $0, ya permite entregar.
- [ ] **Sobrepago:** intenta cobrar más que el saldo.
  - Esperado: error “El pago excede el saldo”.
- [ ] **Editar total:** cambia el total a un valor menor que lo ya cobrado.
  - Esperado: error.

### Aprobación de cotización

- [ ] **Cuota en recepción:** crea una orden con cuota de diagnóstico de $150.
  - Esperado: aparece en el ticket: “Si no autoriza la reparación, se cobra únicamente el diagnóstico de $150.00”.
- [ ] **Subir el total:** en una orden con estimado $1,000, guarda diagnóstico y total $1,500.
  - Esperado: pasa a **Esperando aprobación** y muestra el comparativo.
- [ ] **Intento de reparar:** desde Esperando aprobación intenta avanzar a reparación.
  - Esperado: no hay botón; si se fuerza por API, error “Falta la aprobación del cliente”.
- [ ] **Enviar cotización:** pulsa **Enviar cotización por WhatsApp**.
  - Esperado: abre `wa.me` con diagnóstico, precio anterior/nuevo, cuota y “SÍ/NO”; el detalle muestra la fecha de envío.
- [ ] **Aprobar:** registra respuesta “Sí, adelante” por WhatsApp.
  - Esperado: vuelve a Diagnóstico, la cotización queda aprobada y ya permite reparar.
- [ ] **Rechazar con anticipo mayor:** orden con estimado $500, anticipo $500, cuota $100; sube total a $800 y rechaza.
  - Esperado: total $100, pagado $100, saldo $0, devolución de $400 y estado Rechazado; permite entregar.
- [ ] **Rechazar con anticipo menor:** anticipo $50, cuota $150.
  - Esperado: total $150, saldo $100; no permite entregar hasta cobrar.
- [ ] **Cambiar total después de aprobar:** aprueba $1,500 y luego guarda $1,800.
  - Esperado: nueva versión y vuelve a Esperando aprobación.
- [ ] **Devolución en corte:** tras un rechazo con devolución, revisa Corte.
  - Esperado: lo cobrado es el neto (pagos − devoluciones).

### Documentos y avisos

- [ ] **Ticket:** abre **Ticket** en el detalle.
  - Esperado: HTML de 80 mm con folio, cliente, equipo, pagos y saldo; se puede imprimir.
- [ ] **WhatsApp:** pulsa **Avisar por WhatsApp**.
  - Esperado: abre `wa.me` con el mensaje y el folio; en Listo incluye el saldo.
- [ ] **Escape HTML:** crea una orden con `<script>` en la falla y abre el ticket.
  - Esperado: se muestra como texto, no se ejecuta.

### Búsqueda y corte

- [ ] **Buscar por teléfono/nombre/equipo:** en Órdenes.
  - Esperado: filtra sin perder datos.
- [ ] **Clientes:** busca un cliente y pulsa **Ver órdenes**.
  - Esperado: salta a sus órdenes.
- [ ] **Corte:** abre Corte con la fecha de hoy.
  - Esperado: recibidas, entregadas, cobrado, pendiente y desglose por método coinciden.

### Licencia

- [ ] **Prueba:** abre Ajustes → Licencia.
  - Esperado: estado “Prueba” con 30 días al primer arranque; no bloquea.
- [ ] **Importar licencia:** pega el contenido de `datos/licencia-demo.sml` y guarda.
  - Esperado: “Licencia activa”, cliente y soporte; desaparece el aviso.
- [ ] **Licencia de otro producto:** intenta importar una licencia de POSale.
  - Esperado: error y no se guarda.
- [ ] **Soporte vencido:** importa una licencia con soporte en el pasado.
  - Esperado: aviso de soporte vencido, pero la app sigue funcionando.
- [ ] **Licencia inválida:** altera un carácter del archivo e impórtalo.
  - Esperado: error de firma.

### Persistencia y respaldo

- [ ] **Cerrar y abrir:** detén con `.\detener.ps1`, vuelve a `.\iniciar.ps1`.
  - Esperado: las órdenes siguen ahí.
- [ ] **Copia manual:** Ajustes → **Crear copia de seguridad**.
  - Esperado: aparece la ruta en `.\datos\backups` y el archivo crece.
- [ ] **Copia al arrancar:** cada inicio crea una copia nueva.
  - Esperado: hay archivos `taller-*.db`.
- [ ] **Borrar datos:** `.\reiniciar-datos.ps1`.
  - Esperado: la app arranca vacía y sin órdenes.

### Interfaz

- [ ] **Ventana angosta:** reduce el ancho del navegador.
  - Esperado: el tablero se desplaza horizontal y el detalle usa toda la pantalla.
- [ ] **Teclado:** tabula por el formulario y usa Enter para guardar.
  - Esperado: foco visible y sin trampas.

## Dónde reportar

Anota:

1. Qué hiciste, paso a paso.
2. Qué esperabas.
3. Qué pasó.
4. Captura de pantalla.
5. Si hay error en la consola del navegador (F12 → Console) o en la ventana del servidor.

No uses datos reales de clientes en estas pruebas.
