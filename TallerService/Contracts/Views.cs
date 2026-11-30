namespace TallerService.Contracts;

public sealed record CreateOrderRequest(
    string? CustomerName,
    string? Phone,
    string? Device,
    string? Accessories,
    string? Issue,
    long EstimateCents,
    string? PromisedDate,
    string? Technician,
    long? DepositCents,
    string? DepositMethod);

public sealed record UpdateOrderRequest(
    string? Device,
    string? Accessories,
    string? Issue,
    string? Diagnosis,
    long TotalCents,
    string? PromisedDate,
    string? Technician);

public sealed record ChangeStatusRequest(string? Status, string? Note);

public sealed record AddPaymentRequest(long AmountCents, string? Method);

public sealed record OrderSummary(
    long Id,
    string Folio,
    string Status,
    string CustomerName,
    string Phone,
    string Device,
    long EstimateCents,
    long TotalCents,
    long PaidCents,
    long BalanceCents,
    string? PromisedDate,
    string Technician,
    string CreatedAt,
    string UpdatedAt,
    string? DeliveredAt);

public sealed record PaymentRow(
    long Id,
    long AmountCents,
    string Method,
    string Kind,
    string CreatedAt);

public sealed record EventRow(
    long Id,
    string Type,
    string Detail,
    string CreatedAt);

public sealed record OrderDetail(
    OrderSummary Summary,
    string Accessories,
    string Issue,
    string Diagnosis,
    IReadOnlyList<PaymentRow> Payments,
    IReadOnlyList<EventRow> Events);

public sealed record CustomerRow(
    long Id,
    string Name,
    string Phone,
    string Notes,
    int OrderCount,
    string? LastOrderAt,
    long PendingCents);

public sealed record MethodTotal(string Method, long AmountCents, int Count);

public sealed record DailySummary(
    string Date,
    int ReceivedCount,
    int DeliveredCount,
    long CollectedCents,
    long PendingCents,
    IReadOnlyList<MethodTotal> Payments,
    IReadOnlyDictionary<string, int> StatusCounts);

public sealed record WhatsAppMessage(long OrderId, string Url, string Text);

public sealed record BackupInfo(string Path, long Bytes, string CreatedAt);

public sealed record HealthInfo(string Version, string DatabasePath, int ActiveOrders, int Customers, BackupInfo? LastBackup);
