using Microsoft.Data.Sqlite;
using TallerService.Contracts;
using TallerService.Data;
using TallerService.Models;
using TallerService.Services;

namespace TallerService.Tests;

public sealed class OrderServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly Database _db;
    private readonly OrderService _service;
    private readonly DateTime _now = new(2026, 11, 30, 10, 0, 0);

    public OrderServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "taller-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _db = new Database(Path.Combine(_directory, "taller.db"));
        _db.Initialize();
        _service = new OrderService(_db, () => _now);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch
        {
            // Un archivo WAL puede tardar en liberarse; no afecta la prueba.
        }
    }

    private OrderDetail Crear(
        string name = "Ana Pérez",
        string phone = "5512345678",
        string device = "iPhone 13",
        string issue = "No enciende",
        long estimate = 120_000,
        long deposit = 0,
        string method = PaymentMethods.Efectivo,
        string? promised = "2026-12-02")
    {
        return _service.CreateOrder(new CreateOrderRequest(
            name, phone, device, "Funda y cargador", issue, estimate, promised,
            "Luis", deposit, deposit > 0 ? method : null));
    }

    [Fact]
    public void CrearOrden_GeneraFolioClienteYAnticipo()
    {
        var detail = Crear(deposit: 50_000);

        Assert.Equal("T-000001", detail.Summary.Folio);
        Assert.Equal(OrderStatus.Recibido, detail.Summary.Status);
        Assert.Equal("Ana Pérez", detail.Summary.CustomerName);
        Assert.Equal(50_000, detail.Summary.PaidCents);
        Assert.Equal(70_000, detail.Summary.BalanceCents);
        Assert.Single(detail.Payments);
        Assert.Equal("anticipo", detail.Payments[0].Kind);
        Assert.Equal("efectivo", detail.Payments[0].Method);
        Assert.Contains(detail.Events, e => e.Type == "recibido");
    }

    [Fact]
    public void CrearOrden_ConMismoTelefono_ReutilizaCliente()
    {
        Crear();
        var second = Crear(device: "Samsung A54");

        Assert.Equal("T-000002", second.Summary.Folio);
        Assert.Single(_service.SearchCustomers("5512345678"));
    }

    [Fact]
    public void CrearOrden_RechazaTelefonoInvalido()
    {
        var ex = Assert.Throws<ValidationException>(() => Crear(phone: "123"));
        Assert.Contains("teléfono", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CrearOrden_RechazaAnticipoMayorAlEstimado()
    {
        Assert.Throws<ValidationException>(() => Crear(estimate: 50_000, deposit: 60_000));
    }

    [Fact]
    public void CrearOrden_RechazaFechaPasada()
    {
        Assert.Throws<ValidationException>(() => Crear(promised: "2026-11-01"));
    }

    [Fact]
    public void FlujoCompleto_HastaEntregado()
    {
        var detail = Crear(estimate: 80_000);
        var id = detail.Summary.Id;

        _service.ChangeStatus(id, new ChangeStatusRequest(OrderStatus.Diagnostico, "Pantalla dañada"));
        _service.ChangeStatus(id, new ChangeStatusRequest(OrderStatus.EsperandoRefaccion, null));
        _service.ChangeStatus(id, new ChangeStatusRequest(OrderStatus.Listo, null));
        _service.AddPayment(id, new AddPaymentRequest(80_000, PaymentMethods.Transferencia));
        var delivered = _service.ChangeStatus(id, new ChangeStatusRequest(OrderStatus.Entregado, "Entregado en mostrador"));

        Assert.Equal(OrderStatus.Entregado, delivered.Summary.Status);
        Assert.Equal(0, delivered.Summary.BalanceCents);
        Assert.NotNull(delivered.Summary.DeliveredAt);
        Assert.Contains(delivered.Payments, p => p.Kind == "liquidacion");
        Assert.Equal(6, delivered.Events.Count);
    }

    [Fact]
    public void EntregarConSaldo_Falla()
    {
        var detail = Crear(estimate: 80_000, deposit: 20_000);
        _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Diagnostico, null));
        _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Listo, null));

        var ex = Assert.Throws<ValidationException>(() =>
            _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Entregado, null)));
        Assert.Contains("Falta cobrar", ex.Message);
    }

    [Fact]
    public void PagoExcedeSaldo_Falla()
    {
        var detail = Crear(estimate: 50_000);
        var ex = Assert.Throws<ValidationException>(() =>
            _service.AddPayment(detail.Summary.Id, new AddPaymentRequest(60_000, PaymentMethods.Efectivo)));
        Assert.Contains("excede", ex.Message);
    }

    [Fact]
    public void CancelarConPagos_Falla()
    {
        var detail = Crear(estimate: 50_000, deposit: 10_000);
        Assert.Throws<ValidationException>(() =>
            _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Cancelado, null)));
    }

    [Fact]
    public void ActualizarTotalMenorQuePagado_Falla()
    {
        var detail = Crear(estimate: 50_000, deposit: 20_000);
        Assert.Throws<ValidationException>(() => _service.UpdateOrder(detail.Summary.Id, new UpdateOrderRequest(
            "iPhone 13", "Funda", "No enciende", "Cambio de pantalla", 10_000, null, "Luis")));
    }

    [Fact]
    public void TransicionInvalida_Falla()
    {
        var detail = Crear();
        Assert.Throws<ValidationException>(() =>
            _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Entregado, null)));
    }

    [Fact]
    public void ResumenDiario_SumaPagosYPendientes()
    {
        var a = Crear(phone: "5511111111", estimate: 100_000, deposit: 30_000);
        Crear(phone: "5522222222", estimate: 50_000, deposit: 10_000);
        _service.AddPayment(a.Summary.Id, new AddPaymentRequest(20_000, PaymentMethods.Tarjeta));

        var summary = _service.GetDailySummary("2026-11-30");

        Assert.Equal(2, summary.ReceivedCount);
        Assert.Equal(60_000, summary.CollectedCents);
        Assert.Equal(90_000, summary.PendingCents);
        Assert.Equal(2, summary.StatusCounts[OrderStatus.Recibido]);
        Assert.Contains(summary.Payments, p => p.Method == PaymentMethods.Efectivo && p.AmountCents == 40_000);
    }

    [Fact]
    public void Buscar_EncuentraPorNombreYTelefono()
    {
        Crear(name: "María López", phone: "5598765432", device: "Laptop Lenovo");

        Assert.Single(_service.SearchCustomers("María"));
        Assert.Single(_service.SearchCustomers("9876"));
        Assert.Single(_service.ListOrders("Lenovo"));
        Assert.Empty(_service.ListOrders("PlayStation"));
    }

    [Fact]
    public void WhatsApp_IncluyeFolioSaldoYNumero()
    {
        var detail = Crear(estimate: 90_000, deposit: 30_000);
        _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Diagnostico, null));
        _service.ChangeStatus(detail.Summary.Id, new ChangeStatusRequest(OrderStatus.Listo, null));

        var message = _service.GetWhatsAppMessage(detail.Summary.Id);

        Assert.StartsWith("https://wa.me/525512345678?text=", message.Url);
        Assert.Contains(detail.Summary.Folio, message.Text);
        Assert.Contains("$600.00", message.Text);
        Assert.Contains("listo", message.Text);
    }

    [Fact]
    public void Ticket_EscapaContenidoDelCliente()
    {
        var detail = Crear(name: "<script>alert(1)</script>", issue: "Falla <b>rara</b>");
        var html = TicketService.Render(detail);

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("T-000001", html);
    }

    [Fact]
    public void Backup_CreaArchivoIntegro()
    {
        Crear(estimate: 50_000, deposit: 10_000);
        var backups = new BackupService(_db, Path.Combine(_directory, "backups"));

        var info = backups.Create();

        Assert.True(File.Exists(info.Path));
        Assert.True(info.Bytes > 0);
        using var connection = new SqliteConnection($"Data Source={info.Path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        Assert.Equal("ok", Convert.ToString(command.ExecuteScalar()));
        Assert.Equal(info.Path, backups.Latest()?.Path);
    }

    [Fact]
    public void InicializarDosVeces_NoDuplicaEsquema()
    {
        _db.Initialize();
        _db.Initialize();

        Assert.Equal(0, _service.GetHealth().ActiveOrders);
        Assert.Equal(0, _service.GetHealth().Customers);
    }
}
