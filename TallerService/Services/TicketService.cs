using System.Net;
using System.Text;
using TallerService.Contracts;
using TallerService.Models;

namespace TallerService.Services;

/// <summary>
/// Ticket imprimible en 80 mm. Todo el contenido del cliente se escapa antes
/// de entrar al HTML.
/// </summary>
public static class TicketService
{
    public static string Render(OrderDetail detail, string shopName = "Taller & Servicio Express")
    {
        var o = detail.Summary;
        var sb = new StringBuilder();
        sb.Append("""
            <!doctype html>
            <html lang="es">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Ticket {{FOLIO}}</title>
            <style>
              :root { color-scheme: light; }
              * { box-sizing: border-box; }
              body { margin: 0; padding: 16px; font-family: ui-monospace, "Cascadia Mono", Consolas, monospace; font-size: 12px; color: #111; background: #fff; }
              main { width: 72mm; margin: 0 auto; }
              h1 { font-size: 15px; text-align: center; margin: 0 0 2px; }
              .muted { color: #555; text-align: center; margin: 0 0 10px; }
              .row { display: flex; justify-content: space-between; gap: 8px; padding: 2px 0; }
              .row span:last-child { text-align: right; }
              .divider { border-top: 1px dashed #999; margin: 8px 0; }
              .label { color: #555; }
              .block { white-space: pre-wrap; word-break: break-word; padding: 2px 0 6px; }
              .total { font-size: 15px; font-weight: 700; }
              .saldo { font-size: 14px; font-weight: 700; }
              .footer { text-align: center; color: #555; margin-top: 10px; }
              .actions { width: 72mm; margin: 16px auto 0; display: flex; gap: 8px; }
              button { flex: 1; min-height: 42px; border: 1px solid #ccc; border-radius: 8px; background: #f5f5f5; font: inherit; cursor: pointer; }
              @media print { .actions { display: none; } body { padding: 0; } main { width: auto; } }
              @page { size: 80mm auto; margin: 4mm; }
            </style>
            </head>
            <body>
            <main>
              <h1>{{SHOP}}</h1>
              <p class="muted">Comprobante de recepción y servicio</p>
              <div class="row"><span class="label">Folio</span><span><strong>{{FOLIO}}</strong></span></div>
              <div class="row"><span class="label">Fecha</span><span>{{FECHA}}</span></div>
              <div class="row"><span class="label">Cliente</span><span>{{CLIENTE}}</span></div>
              <div class="row"><span class="label">Teléfono</span><span>{{TELEFONO}}</span></div>
              <div class="divider"></div>
              <div class="row"><span class="label">Equipo</span><span>{{EQUIPO}}</span></div>
              <div class="row"><span class="label">Estado</span><span>{{ESTADO}}</span></div>
              <div class="label">Accesorios</div>
              <div class="block">{{ACCESORIOS}}</div>
              <div class="label">Falla reportada</div>
              <div class="block">{{FALLA}}</div>
              <div class="label">Diagnóstico</div>
              <div class="block">{{DIAGNOSTICO}}</div>
              <div class="label">Promesa</div>
              <div class="block">{{PROMESA}}</div>
              <div class="divider"></div>
              <div class="row total"><span>Total</span><span>{{TOTAL}}</span></div>
              <div class="row"><span class="label">Diagnóstico si rechaza</span><span>{{CUOTA}}</span></div>
              {{PAGOS}}
              <div class="row saldo"><span>Saldo</span><span>{{SALDO}}</span></div>
              <div class="divider"></div>
              <p class="footer">Conserve este ticket para recoger su equipo.<br>Gracias por su preferencia.</p>
              <p class="footer">{{LEYENDA_CUOTA}}</p>
            </main>
            <div class="actions">
              <button onclick="window.print()">Imprimir</button>
              <button onclick="window.close()">Cerrar</button>
            </div>
            </body>
            </html>
            """);

        var pagos = new StringBuilder();
        if (detail.Payments.Count > 0)
        {
            pagos.Append("<div class=\"divider\"></div><div class=\"label\">Pagos</div>");
            foreach (var p in detail.Payments)
            {
                pagos.Append("<div class=\"row\"><span>")
                    .Append(Html(p.Kind))
                    .Append(" · ")
                    .Append(Html(p.Method))
                    .Append("</span><span>")
                    .Append(Money.Format(p.AmountCents))
                    .Append("</span></div>");
            }
            pagos.Append("<div class=\"row\"><span class=\"label\">Pagado</span><span>")
                .Append(Money.Format(o.PaidCents))
                .Append("</span></div>");
        }

        return sb.ToString()
            .Replace("{{SHOP}}", Html(shopName))
            .Replace("{{FOLIO}}", Html(o.Folio))
            .Replace("{{FECHA}}", Html(o.CreatedAt.Replace('T', ' ')))
            .Replace("{{CLIENTE}}", Html(o.CustomerName))
            .Replace("{{TELEFONO}}", Html(o.Phone))
            .Replace("{{EQUIPO}}", Html(o.Device))
            .Replace("{{ESTADO}}", Html(EtiquetaEstado(o.Status)))
            .Replace("{{ACCESORIOS}}", Html(string.IsNullOrWhiteSpace(detail.Accessories) ? "Ninguno" : detail.Accessories))
            .Replace("{{FALLA}}", Html(detail.Issue))
            .Replace("{{DIAGNOSTICO}}", Html(string.IsNullOrWhiteSpace(detail.Diagnosis) ? "Pendiente" : detail.Diagnosis))
            .Replace("{{PROMESA}}", Html(o.PromisedDate ?? "Sin fecha"))
            .Replace("{{TOTAL}}", Money.Format(o.TotalCents))
            .Replace("{{CUOTA}}", Money.Format(o.DiagnosisFeeCents))
            .Replace("{{LEYENDA_CUOTA}}", o.DiagnosisFeeCents > 0
                ? $"Si no autoriza la reparación, se cobra únicamente el diagnóstico de {Money.Format(o.DiagnosisFeeCents)}."
                : string.Empty)
            .Replace("{{PAGOS}}", pagos.ToString())
            .Replace("{{SALDO}}", Money.Format(o.BalanceCents));
    }

    public static string EtiquetaEstado(string status) => status switch
    {
        OrderStatus.Recibido => "Recibido",
        OrderStatus.Diagnostico => "En diagnóstico",
        OrderStatus.EsperandoRefaccion => "Esperando refacción",
        OrderStatus.Listo => "Listo para entrega",
        OrderStatus.Entregado => "Entregado",
        OrderStatus.Cancelado => "Cancelado",
        _ => status,
    };

    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
