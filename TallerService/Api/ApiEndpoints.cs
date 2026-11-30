using TallerService.Contracts;
using TallerService.Services;

namespace TallerService.Api;

public static class ApiEndpoints
{
    public static void Map(WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", (OrderService orders, BackupService backups) =>
        {
            var health = orders.GetHealth() with { LastBackup = backups.Latest() };
            return Results.Ok(health);
        });

        api.MapGet("/board", (OrderService orders) => Results.Ok(orders.GetBoard()));

        api.MapGet("/orders", (string? q, string? status, OrderService orders) =>
            Results.Ok(orders.ListOrders(q, status)));

        api.MapGet("/orders/{id:long}", (long id, OrderService orders) =>
            Results.Ok(orders.GetOrder(id)));

        api.MapPost("/orders", (CreateOrderRequest request, OrderService orders) =>
        {
            var created = orders.CreateOrder(request);
            return Results.Created($"/api/orders/{created.Summary.Id}", created);
        });

        api.MapPut("/orders/{id:long}", (long id, UpdateOrderRequest request, OrderService orders) =>
            Results.Ok(orders.UpdateOrder(id, request)));

        api.MapPost("/orders/{id:long}/status", (long id, ChangeStatusRequest request, OrderService orders) =>
            Results.Ok(orders.ChangeStatus(id, request)));

        api.MapPost("/orders/{id:long}/payments", (long id, AddPaymentRequest request, OrderService orders) =>
            Results.Ok(orders.AddPayment(id, request)));

        api.MapGet("/orders/{id:long}/ticket", (long id, OrderService orders) =>
        {
            var detail = orders.GetOrder(id);
            return Results.Content(TicketService.Render(detail), "text/html; charset=utf-8");
        });

        api.MapGet("/orders/{id:long}/whatsapp", (long id, OrderService orders) =>
            Results.Ok(orders.GetWhatsAppMessage(id)));

        api.MapPost("/orders/{id:long}/quote/sent", (long id, QuoteSentRequest request, OrderService orders) =>
            Results.Ok(orders.MarkQuoteSent(id, request)));

        api.MapPost("/orders/{id:long}/decision", (long id, DecisionRequest request, OrderService orders) =>
            Results.Ok(orders.RegisterDecision(id, request)));

        api.MapGet("/customers", (string? q, OrderService orders) =>
            Results.Ok(orders.SearchCustomers(q)));

        api.MapGet("/customers/{id:long}/orders", (long id, OrderService orders) =>
            Results.Ok(orders.GetCustomerOrders(id)));

        api.MapGet("/summary", (string? date, OrderService orders) =>
            Results.Ok(orders.GetDailySummary(date)));

        api.MapGet("/health/report", (HealthReportService health) => Results.Ok(health.Write()));

        api.MapGet("/license", (LicenseService license) => Results.Ok(license.GetInfo()));

        api.MapPost("/license", (LicenseImportRequest request, LicenseService license, HealthReportService health) =>
        {
            var info = license.Import(request.Content ?? string.Empty);
            health.Write();
            return Results.Ok(info);
        });

        api.MapPost("/backup", (BackupService backups, HealthReportService health) =>
        {
            var info = backups.Create();
            health.Write();
            return Results.Ok(info);
        });

        api.MapGet("/backup", (BackupService backups) =>
            backups.Latest() is { } info ? Results.Ok(info) : Results.NoContent());
    }
}
