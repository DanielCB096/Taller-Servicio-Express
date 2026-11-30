namespace TallerService.Models;

/// <summary>
/// Estados de una orden de reparación. El flujo es lineal con retornos
/// controlados; entregado y cancelado son terminales.
/// </summary>
public static class OrderStatus
{
    public const string Recibido = "recibido";
    public const string Diagnostico = "diagnostico";
    public const string EsperandoRefaccion = "esperando_refaccion";
    public const string EsperandoAprobacion = "esperando_aprobacion";
    public const string Listo = "listo";
    public const string Rechazado = "rechazado";
    public const string Entregado = "entregado";
    public const string Cancelado = "cancelado";

    public static readonly string[] Todos =
    [
        Recibido,
        Diagnostico,
        EsperandoRefaccion,
        EsperandoAprobacion,
        Listo,
        Rechazado,
        Entregado,
        Cancelado,
    ];

    public static readonly string[] Activos =
    [
        Recibido,
        Diagnostico,
        EsperandoRefaccion,
        EsperandoAprobacion,
        Listo,
        Rechazado,
    ];

    public static bool EsValido(string? estado) =>
        !string.IsNullOrWhiteSpace(estado) && Todos.Contains(estado);

    public static bool PuedeTransicionar(string desde, string hacia)
    {
        if (desde == hacia) return false;

        return desde switch
        {
            Recibido => hacia is Diagnostico or Cancelado,
            Diagnostico => hacia is EsperandoRefaccion or Listo or Cancelado,
            EsperandoRefaccion => hacia is Diagnostico or Listo or Cancelado,
            Listo => hacia is Entregado or EsperandoRefaccion or Cancelado,
            Rechazado => hacia is Entregado,
            _ => false,
        };
    }
}

public static class QuoteDecisions
{
    public const string Pendiente = "pendiente";
    public const string Aprobada = "aprobada";
    public const string Rechazada = "rechazada";

    public static readonly string[] Todas = [Pendiente, Aprobada, Rechazada];

    public static bool EsValida(string? decision) =>
        !string.IsNullOrWhiteSpace(decision) && Todas.Contains(decision);
}

public static class DecisionChannels
{
    public const string WhatsApp = "whatsapp";
    public const string Llamada = "llamada";
    public const string Presencial = "presencial";

    public static readonly string[] Todos = [WhatsApp, Llamada, Presencial];

    public static bool EsValido(string? channel) =>
        !string.IsNullOrWhiteSpace(channel) && Todos.Contains(channel);
}

public static class PaymentMethods
{
    public const string Efectivo = "efectivo";
    public const string Transferencia = "transferencia";
    public const string Tarjeta = "tarjeta";
    public const string Otro = "otro";

    public static readonly string[] Todos = [Efectivo, Transferencia, Tarjeta, Otro];

    public static bool EsValido(string? metodo) =>
        !string.IsNullOrWhiteSpace(metodo) && Todos.Contains(metodo);
}
