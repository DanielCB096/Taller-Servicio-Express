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
