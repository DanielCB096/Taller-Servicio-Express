using System.Globalization;
using Microsoft.Data.Sqlite;
using TallerService.Contracts;
using TallerService.Data;
using TallerService.Models;

namespace TallerService.Services;

public sealed class ValidationException(string message) : Exception(message);
public sealed class NotFoundException(string message) : Exception(message);

public sealed class OrderService
{
    private readonly Database _db;
    private readonly Func<DateTime> _now;

    public OrderService(Database db, Func<DateTime>? now = null)
    {
        _db = db;
        _now = now ?? (() => DateTime.Now);
    }

    public OrderDetail CreateOrder(CreateOrderRequest request)
    {
        var customerName = Texto(request.CustomerName, "El nombre del cliente", 100);
        var phone = Texto(request.Phone, "El teléfono", 30);
        var device = Texto(request.Device, "El equipo", 120);
        var issue = Texto(request.Issue, "La falla reportada", 500);
        var accessories = Texto(request.Accessories, "Los accesorios", 300, requerido: false);
        var technician = Texto(request.Technician, "El técnico", 80, requerido: false);
        var phoneDigits = NormalizarTelefono(phone);

        if (request.EstimateCents < 0 || request.EstimateCents > 100_000_000)
        {
            throw new ValidationException("El precio estimado no es válido.");
        }

        var diagnosisFee = request.DiagnosisFeeCents ?? 0;
        if (diagnosisFee < 0 || diagnosisFee > 100_000_000)
        {
            throw new ValidationException("La cuota de diagnóstico no es válida.");
        }

        var deposit = request.DepositCents ?? 0;
        if (deposit < 0 || deposit > request.EstimateCents)
        {
            throw new ValidationException("El anticipo no puede ser mayor que el precio estimado.");
        }
        if (deposit > 0 && request.EstimateCents == 0)
        {
            throw new ValidationException("Registra un precio estimado antes de cobrar un anticipo.");
        }

        var depositMethod = request.DepositMethod?.Trim().ToLowerInvariant();
        if (deposit > 0 && !PaymentMethods.EsValido(depositMethod))
        {
            throw new ValidationException("El método del anticipo no es válido.");
        }

        var now = _now();
        var nowText = Iso(now);
        var promised = FechaPromesa(request.PromisedDate, DateOnly.FromDateTime(now));

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var customerId = Database.ScalarLong(
                connection,
                "SELECT id FROM customers WHERE phone_digits = @phone;",
                cmd => cmd.Parameters.AddWithValue("@phone", phoneDigits));

            if (customerId == 0)
            {
                Database.Exec(connection, """
                    INSERT INTO customers (name, phone, phone_digits, notes, created_at)
                    VALUES (@name, @phone, @digits, '', @now);
                    """, cmd =>
                {
                    cmd.Parameters.AddWithValue("@name", customerName);
                    cmd.Parameters.AddWithValue("@phone", phone);
                    cmd.Parameters.AddWithValue("@digits", phoneDigits);
                    cmd.Parameters.AddWithValue("@now", nowText);
                });
                customerId = Database.ScalarLong(connection, "SELECT last_insert_rowid();");
            }
            else
            {
                Database.Exec(connection, "UPDATE customers SET name = @name WHERE id = @id AND name <> @name;", cmd =>
                {
                    cmd.Parameters.AddWithValue("@name", customerName);
                    cmd.Parameters.AddWithValue("@id", customerId);
                });
            }

            Database.Exec(connection, """
                INSERT INTO orders
                    (folio, customer_id, device, accessories, issue, diagnosis, status,
                     estimate_cents, total_cents, diagnosis_fee_cents, promised_date,
                     technician, created_at, updated_at, delivered_at)
                VALUES
                    (NULL, @customer, @device, @accessories, @issue, '', @status,
                     @estimate, @estimate, @fee, @promised, @technician, @now, @now, NULL);
                """, cmd =>
            {
                cmd.Parameters.AddWithValue("@customer", customerId);
                cmd.Parameters.AddWithValue("@device", device);
                cmd.Parameters.AddWithValue("@accessories", accessories);
                cmd.Parameters.AddWithValue("@issue", issue);
                cmd.Parameters.AddWithValue("@status", OrderStatus.Recibido);
                cmd.Parameters.AddWithValue("@estimate", request.EstimateCents);
                cmd.Parameters.AddWithValue("@fee", diagnosisFee);
                cmd.Parameters.AddWithValue("@promised", (object?)promised ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@technician", technician);
                cmd.Parameters.AddWithValue("@now", nowText);
            });

            var orderId = Database.ScalarLong(connection, "SELECT last_insert_rowid();");
            var folio = $"T-{orderId:D6}";
            Database.Exec(connection, "UPDATE orders SET folio = @folio WHERE id = @id;", cmd =>
            {
                cmd.Parameters.AddWithValue("@folio", folio);
                cmd.Parameters.AddWithValue("@id", orderId);
            });

            if (deposit > 0)
            {
                InsertPayment(connection, orderId, deposit, depositMethod!, "anticipo", nowText);
            }

            InsertEvent(connection, orderId, "recibido", deposit > 0
                ? $"Orden creada con anticipo de {Money.Format(deposit)}."
                : "Orden creada.", nowText);

            Database.Commit(connection);
            return GetOrder(orderId);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public IReadOnlyList<OrderSummary> GetBoard()
    {
        var since = Iso(_now().AddDays(-7));
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SummarySelect + "\n" + """
            WHERE o.status <> @cancelado
              AND (o.status <> @entregado OR o.delivered_at >= @since)
            ORDER BY
              CASE o.status
                WHEN 'recibido' THEN 1
                WHEN 'diagnostico' THEN 2
                WHEN 'esperando_refaccion' THEN 3
                WHEN 'listo' THEN 4
                WHEN 'entregado' THEN 5
                ELSE 6
              END,
              o.created_at ASC;
            """;
        command.Parameters.AddWithValue("@cancelado", OrderStatus.Cancelado);
        command.Parameters.AddWithValue("@entregado", OrderStatus.Entregado);
        command.Parameters.AddWithValue("@since", since);
        return ReadSummaries(command);
    }

    public IReadOnlyList<OrderSummary> ListOrders(string? query, string? status = null)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        var term = string.IsNullOrWhiteSpace(query) ? null : $"%{query.Trim()}%";
        var state = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();

        command.CommandText = SummarySelect + "\n" + """
            WHERE o.status <> @cancelado
              AND (@status IS NULL OR o.status = @status)
              AND (@term IS NULL OR o.folio LIKE @term OR c.name LIKE @term
                   OR c.phone_digits LIKE @term OR o.device LIKE @term)
            ORDER BY o.created_at DESC
            LIMIT 100;
            """;
        command.Parameters.AddWithValue("@cancelado", OrderStatus.Cancelado);
        command.Parameters.AddWithValue("@status", (object?)state ?? DBNull.Value);
        command.Parameters.AddWithValue("@term", (object?)term ?? DBNull.Value);
        return ReadSummaries(command);
    }

    public OrderDetail GetOrder(long id)
    {
        using var connection = _db.Open();
        var summary = GetSummary(connection, id);
        if (summary is null)
        {
            throw new NotFoundException("La orden no existe.");
        }

        string accessories, issue, diagnosis;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT accessories, issue, diagnosis FROM orders WHERE id = @id;";
            command.Parameters.AddWithValue("@id", id);
            using var reader = command.ExecuteReader();
            reader.Read();
            accessories = reader.GetString(0);
            issue = reader.GetString(1);
            diagnosis = reader.GetString(2);
        }

        return new OrderDetail(summary, accessories, issue, diagnosis, GetPayments(connection, id), GetRefunds(connection, id), GetEvents(connection, id), GetLatestQuote(connection, id));
    }

    public OrderDetail UpdateOrder(long id, UpdateOrderRequest request)
    {
        var device = Texto(request.Device, "El equipo", 120);
        var issue = Texto(request.Issue, "La falla reportada", 500);
        var diagnosis = Texto(request.Diagnosis, "El diagnóstico", 1000, requerido: false);
        var accessories = Texto(request.Accessories, "Los accesorios", 300, requerido: false);
        var technician = Texto(request.Technician, "El técnico", 80, requerido: false);

        if (request.TotalCents < 0 || request.TotalCents > 100_000_000)
        {
            throw new ValidationException("El total no es válido.");
        }

        var now = _now();
        var promised = FechaPromesa(request.PromisedDate, DateOnly.FromDateTime(now));

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var summary = GetSummary(connection, id) ?? throw new NotFoundException("La orden no existe.");
            if (summary.Status is OrderStatus.Entregado or OrderStatus.Cancelado or OrderStatus.Rechazado)
            {
                throw new ValidationException("Una orden cerrada no se puede editar.");
            }
            if (request.TotalCents < summary.PaidCents)
            {
                throw new ValidationException("El total no puede ser menor que lo ya cobrado.");
            }

            var latest = GetLatestQuote(connection, id);
            var requiresApproval = request.TotalCents > summary.EstimateCents;
            var newStatus = summary.Status;
            var newVersion = false;

            if (requiresApproval)
            {
                if (latest is null || latest.TotalCents != request.TotalCents)
                {
                    InsertQuoteVersion(connection, id, request.TotalCents, summary.DiagnosisFeeCents,
                        diagnosis, Iso(now));
                    newVersion = true;
                    newStatus = OrderStatus.EsperandoAprobacion;
                }
                else if (latest.Decision == QuoteDecisions.Pendiente)
                {
                    newStatus = OrderStatus.EsperandoAprobacion;
                }
                else if (latest.Decision == QuoteDecisions.Aprobada)
                {
                    newStatus = summary.Status == OrderStatus.EsperandoAprobacion
                        ? OrderStatus.Diagnostico
                        : summary.Status;
                }
            }
            else if (summary.Status == OrderStatus.EsperandoAprobacion)
            {
                newStatus = OrderStatus.Diagnostico;
            }

            if (newStatus == OrderStatus.Recibido && !string.IsNullOrWhiteSpace(diagnosis))
            {
                newStatus = requiresApproval ? OrderStatus.EsperandoAprobacion : OrderStatus.Diagnostico;
            }

            Database.Exec(connection, """
                UPDATE orders
                SET device = @device, accessories = @accessories, issue = @issue,
                    diagnosis = @diagnosis, total_cents = @total, status = @status,
                    promised_date = @promised, technician = @technician, updated_at = @now
                WHERE id = @id;
                """, cmd =>
            {
                cmd.Parameters.AddWithValue("@device", device);
                cmd.Parameters.AddWithValue("@accessories", accessories);
                cmd.Parameters.AddWithValue("@issue", issue);
                cmd.Parameters.AddWithValue("@diagnosis", diagnosis);
                cmd.Parameters.AddWithValue("@total", request.TotalCents);
                cmd.Parameters.AddWithValue("@status", newStatus);
                cmd.Parameters.AddWithValue("@promised", (object?)promised ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@technician", technician);
                cmd.Parameters.AddWithValue("@now", Iso(now));
                cmd.Parameters.AddWithValue("@id", id);
            });

            InsertEvent(connection, id, "actualizado",
                $"Total actualizado a {Money.Format(request.TotalCents)}.", Iso(now));
            if (newVersion)
            {
                InsertEvent(connection, id, "cotizacion",
                    $"Nueva cotización por {Money.Format(request.TotalCents)}; requiere aprobación.",
                    Iso(now));
            }
            if (newStatus == OrderStatus.EsperandoAprobacion && summary.Status != OrderStatus.EsperandoAprobacion)
            {
                InsertEvent(connection, id, "aprobacion_pendiente", "Se pidió aprobación al cliente.", Iso(now));
            }
            Database.Commit(connection);
            return GetOrder(id);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public OrderDetail ChangeStatus(long id, ChangeStatusRequest request)
    {
        var target = request.Status?.Trim().ToLowerInvariant();
        if (!OrderStatus.EsValido(target))
        {
            throw new ValidationException("El estado no es válido.");
        }

        var note = Texto(request.Note, "La nota", 500, requerido: false);
        var now = _now();

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var summary = GetSummary(connection, id) ?? throw new NotFoundException("La orden no existe.");
            if (summary.Status == target)
            {
                Database.Rollback(connection);
                return GetOrder(id);
            }
            if (!OrderStatus.PuedeTransicionar(summary.Status, target!))
            {
                throw new ValidationException($"No se puede pasar de {summary.Status} a {target}.");
            }
            if (summary.Status == OrderStatus.Diagnostico
                && target is OrderStatus.EsperandoRefaccion or OrderStatus.Listo
                && summary.TotalCents > summary.EstimateCents
                && !TieneAprobacionVigente(connection, id, summary.TotalCents))
            {
                throw new ValidationException("Falta la aprobación del cliente para esta cotización.");
            }
            if (target == OrderStatus.Entregado && summary.BalanceCents > 0)
            {
                throw new ValidationException($"Falta cobrar {Money.Format(summary.BalanceCents)} antes de entregar.");
            }
            if (target == OrderStatus.Cancelado && summary.PaidCents > 0)
            {
                throw new ValidationException("No se puede cancelar una orden con pagos registrados.");
            }

            Database.Exec(connection, """
                UPDATE orders
                SET status = @status, updated_at = @now, delivered_at = @delivered
                WHERE id = @id;
                """, cmd =>
            {
                cmd.Parameters.AddWithValue("@status", target);
                cmd.Parameters.AddWithValue("@now", Iso(now));
                cmd.Parameters.AddWithValue("@delivered", target == OrderStatus.Entregado ? Iso(now) : DBNull.Value);
                cmd.Parameters.AddWithValue("@id", id);
            });

            var detail = string.IsNullOrWhiteSpace(note)
                ? $"{summary.Status} → {target}"
                : $"{summary.Status} → {target}: {note}";
            InsertEvent(connection, id, "estado", detail, Iso(now));
            Database.Commit(connection);
            return GetOrder(id);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public OrderDetail AddPayment(long id, AddPaymentRequest request)
    {
        if (request.AmountCents <= 0)
        {
            throw new ValidationException("El pago debe ser mayor a cero.");
        }

        var method = request.Method?.Trim().ToLowerInvariant();
        if (!PaymentMethods.EsValido(method))
        {
            throw new ValidationException("El método de pago no es válido.");
        }

        var now = _now();
        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var summary = GetSummary(connection, id) ?? throw new NotFoundException("La orden no existe.");
            if (summary.Status is OrderStatus.Entregado or OrderStatus.Cancelado)
            {
                throw new ValidationException("La orden ya está cerrada.");
            }
            if (request.AmountCents > summary.BalanceCents)
            {
                throw new ValidationException(
                    $"El pago excede el saldo de {Money.Format(summary.BalanceCents)}.");
            }

            var kind = request.AmountCents == summary.BalanceCents
                ? "liquidacion"
                : summary.PaidCents == 0 ? "anticipo" : "abono";

            InsertPayment(connection, id, request.AmountCents, method!, kind, Iso(now));
            InsertEvent(connection, id, "pago",
                $"{Money.Format(request.AmountCents)} ({method}).", Iso(now));
            Database.Commit(connection);
            return GetOrder(id);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public IReadOnlyList<CustomerRow> SearchCustomers(string? query)
    {
        var term = string.IsNullOrWhiteSpace(query) ? null : $"%{query.Trim()}%";
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.id, c.name, c.phone, c.notes,
                   COUNT(o.id) AS order_count,
                   MAX(o.created_at) AS last_order_at,
                   COALESCE(SUM(CASE WHEN o.status NOT IN ('entregado','cancelado')
                        THEN o.total_cents - (COALESCE(p.paid, 0) - COALESCE(r.refunded, 0))
                        ELSE 0 END), 0) AS pending
            FROM customers c
            LEFT JOIN orders o ON o.customer_id = c.id
            LEFT JOIN (SELECT order_id, SUM(amount_cents) AS paid FROM payments GROUP BY order_id) p
                   ON p.order_id = o.id
            LEFT JOIN (SELECT order_id, SUM(amount_cents) AS refunded FROM refunds GROUP BY order_id) r
                   ON r.order_id = o.id
            WHERE (@term IS NULL OR c.name LIKE @term OR c.phone_digits LIKE @term)
            GROUP BY c.id
            ORDER BY last_order_at DESC
            LIMIT 50;
            """;
        command.Parameters.AddWithValue("@term", (object?)term ?? DBNull.Value);

        var result = new List<CustomerRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new CustomerRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetInt64(6)));
        }
        return result;
    }

    public IReadOnlyList<OrderSummary> GetCustomerOrders(long customerId)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SummarySelect + "\n" + """
            WHERE o.customer_id = @customer
            ORDER BY o.created_at DESC
            LIMIT 100;
            """;
        command.Parameters.AddWithValue("@customer", customerId);
        return ReadSummaries(command);
    }

    public DailySummary GetDailySummary(string? date = null)
    {
        var day = string.IsNullOrWhiteSpace(date)
            ? DateOnly.FromDateTime(_now())
            : ParseDate(date);
        var start = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";
        var end = day.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";

        using var connection = _db.Open();
        var received = Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM orders WHERE created_at >= @start AND created_at < @end;",
            cmd => AddRange(cmd, start, end));
        var delivered = Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM orders WHERE delivered_at >= @start AND delivered_at < @end;",
            cmd => AddRange(cmd, start, end));

        var payments = new List<MethodTotal>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT method, SUM(amount), SUM(cnt)
                FROM (
                    SELECT method, amount_cents AS amount, 1 AS cnt
                    FROM payments WHERE created_at >= @start AND created_at < @end
                    UNION ALL
                    SELECT method, -amount_cents AS amount, 1 AS cnt
                    FROM refunds WHERE created_at >= @start AND created_at < @end
                )
                GROUP BY method
                ORDER BY method;
                """;
            AddRange(command, start, end);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                payments.Add(new MethodTotal(reader.GetString(0), reader.GetInt64(1), reader.GetInt32(2)));
            }
        }

        var pending = Database.ScalarLong(connection, """
            SELECT COALESCE(SUM(o.total_cents - (COALESCE(p.paid, 0) - COALESCE(r.refunded, 0))), 0)
            FROM orders o
            LEFT JOIN (SELECT order_id, SUM(amount_cents) AS paid FROM payments GROUP BY order_id) p
                   ON p.order_id = o.id
            LEFT JOIN (SELECT order_id, SUM(amount_cents) AS refunded FROM refunds GROUP BY order_id) r
                   ON r.order_id = o.id
            WHERE o.status NOT IN ('entregado', 'cancelado');
            """);

        var counts = new Dictionary<string, int>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT status, COUNT(*) FROM orders WHERE status NOT IN ('entregado','cancelado') GROUP BY status;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                counts[reader.GetString(0)] = reader.GetInt32(1);
            }
        }

        return new DailySummary(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            received,
            delivered,
            payments.Sum(p => p.AmountCents),
            pending,
            payments,
            counts);
    }

    public WhatsAppMessage GetWhatsAppMessage(long id)
    {
        var order = GetOrder(id);
        var digits = NormalizarTelefono(order.Summary.Phone);
        var number = digits.Length == 10 ? "52" + digits : digits;
        var saldo = order.Summary.BalanceCents;

        var mensaje = order.Summary.Status switch
        {
            OrderStatus.Recibido =>
                $"Hola {order.Summary.CustomerName}, recibimos tu {order.Summary.Device} (folio {order.Summary.Folio}). Te avisamos cuando esté listo.",
            OrderStatus.Diagnostico =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) está en diagnóstico. Te avisamos cuando tengamos el resultado.",
            OrderStatus.EsperandoAprobacion =>
                $"Hola {order.Summary.CustomerName}, ya revisamos tu {order.Summary.Device} (folio {order.Summary.Folio}). " +
                $"Diagnóstico: {(string.IsNullOrWhiteSpace(order.Diagnosis) ? "revisión terminada" : order.Diagnosis)}. " +
                $"La reparación cuesta {Money.Format(order.Summary.TotalCents)} (antes {Money.Format(order.Summary.EstimateCents)}). " +
                $"Si no autorizas, se cobra solo el diagnóstico de {Money.Format(order.Summary.DiagnosisFeeCents)}. " +
                "Responde SÍ para autorizar o NO para rechazar.",
            OrderStatus.Rechazado =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) está listo para recoger sin reparar. " +
                $"Saldo por diagnóstico: {Money.Format(order.Summary.BalanceCents > 0 ? order.Summary.BalanceCents : order.Summary.DiagnosisFeeCents)}.",
            OrderStatus.EsperandoRefaccion =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) está esperando una refacción. Te avisamos en cuanto llegue.",
            OrderStatus.Listo when saldo > 0 =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) ya está listo. Saldo pendiente: {Money.Format(saldo)}. Te esperamos.",
            OrderStatus.Listo =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) ya está listo. No hay saldo pendiente. Te esperamos.",
            OrderStatus.Entregado =>
                $"Hola {order.Summary.CustomerName}, gracias por tu preferencia. Tu {order.Summary.Device} (folio {order.Summary.Folio}) fue entregado.",
            _ =>
                $"Hola {order.Summary.CustomerName}, tu {order.Summary.Device} (folio {order.Summary.Folio}) está en proceso.",
        };

        var url = $"https://wa.me/{number}?text={Uri.EscapeDataString(mensaje)}";
        return new WhatsAppMessage(id, url, mensaje);
    }

    public OrderDetail MarkQuoteSent(long id, QuoteSentRequest request)
    {
        var text = Texto(request.Text, "El texto enviado", 2000);
        var now = _now();

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var summary = GetSummary(connection, id) ?? throw new NotFoundException("La orden no existe.");
            if (summary.Status != OrderStatus.EsperandoAprobacion)
            {
                throw new ValidationException("La orden no está esperando aprobación.");
            }

            var quote = GetLatestQuote(connection, id)
                ?? throw new ValidationException("No hay una cotización pendiente.");
            if (quote.Decision != QuoteDecisions.Pendiente)
            {
                throw new ValidationException("La cotización ya tiene una decisión registrada.");
            }

            Database.Exec(connection, """
                UPDATE quote_versions SET sent_text = @text, sent_at = @now WHERE id = @id;
                """, cmd =>
            {
                cmd.Parameters.AddWithValue("@text", text);
                cmd.Parameters.AddWithValue("@now", Iso(now));
                cmd.Parameters.AddWithValue("@id", quote.Id);
            });
            InsertEvent(connection, id, "cotizacion_enviada",
                $"Cotización v{quote.Version} enviada por WhatsApp.", Iso(now));
            Database.Commit(connection);
            return GetOrder(id);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public OrderDetail RegisterDecision(long id, DecisionRequest request)
    {
        var decision = request.Decision?.Trim().ToLowerInvariant();
        if (decision is not (QuoteDecisions.Aprobada or QuoteDecisions.Rechazada))
        {
            throw new ValidationException("La decisión debe ser aprobada o rechazada.");
        }

        var channel = request.Channel?.Trim().ToLowerInvariant();
        if (!DecisionChannels.EsValido(channel))
        {
            throw new ValidationException("El canal de la respuesta no es válido.");
        }

        var responseText = Texto(request.ResponseText, "La respuesta del cliente", 1000);
        var evidencePath = Texto(request.EvidencePath, "La referencia de evidencia", 500, requerido: false);
        var capturedBy = Texto(request.CapturedBy, "Quién capturó", 80, requerido: false);
        if (string.IsNullOrWhiteSpace(capturedBy)) capturedBy = "Mostrador";
        var decidedAt = ParseDecisionDate(request.DecidedAt, _now());
        var now = _now();

        using var connection = _db.Open();
        Database.BeginImmediate(connection);
        try
        {
            var summary = GetSummary(connection, id) ?? throw new NotFoundException("La orden no existe.");
            if (summary.Status != OrderStatus.EsperandoAprobacion)
            {
                throw new ValidationException("La orden no está esperando aprobación.");
            }

            var quote = GetLatestQuote(connection, id)
                ?? throw new ValidationException("No hay una cotización pendiente.");
            if (quote.Decision != QuoteDecisions.Pendiente)
            {
                throw new ValidationException("La cotización ya tiene una decisión registrada.");
            }

            Database.Exec(connection, """
                UPDATE quote_versions
                SET decision = @decision, decided_at = @decided, channel = @channel,
                    response_text = @response, evidence_path = @evidence, captured_by = @captured
                WHERE id = @id;
                """, cmd =>
            {
                cmd.Parameters.AddWithValue("@decision", decision);
                cmd.Parameters.AddWithValue("@decided", decidedAt);
                cmd.Parameters.AddWithValue("@channel", channel);
                cmd.Parameters.AddWithValue("@response", responseText);
                cmd.Parameters.AddWithValue("@evidence", string.IsNullOrWhiteSpace(evidencePath) ? DBNull.Value : evidencePath);
                cmd.Parameters.AddWithValue("@captured", capturedBy);
                cmd.Parameters.AddWithValue("@id", quote.Id);
            });

            if (decision == QuoteDecisions.Aprobada)
            {
                Database.Exec(connection, """
                    UPDATE orders SET status = @status, updated_at = @now WHERE id = @id;
                    """, cmd =>
                {
                    cmd.Parameters.AddWithValue("@status", OrderStatus.Diagnostico);
                    cmd.Parameters.AddWithValue("@now", Iso(now));
                    cmd.Parameters.AddWithValue("@id", id);
                });
                InsertEvent(connection, id, "cotizacion_aprobada",
                    $"Cliente aprobó {Money.Format(quote.TotalCents)} por {channel}.", Iso(now));
            }
            else
            {
                var fee = summary.DiagnosisFeeCents;
                var refund = Math.Max(0, summary.PaidCents - fee);
                var refundMethod = request.RefundMethod?.Trim().ToLowerInvariant();
                if (refund > 0 && !PaymentMethods.EsValido(refundMethod))
                {
                    throw new ValidationException("El método de la devolución no es válido.");
                }

                Database.Exec(connection, """
                    UPDATE orders SET total_cents = @total, status = @status, updated_at = @now WHERE id = @id;
                    """, cmd =>
                {
                    cmd.Parameters.AddWithValue("@total", fee);
                    cmd.Parameters.AddWithValue("@status", OrderStatus.Rechazado);
                    cmd.Parameters.AddWithValue("@now", Iso(now));
                    cmd.Parameters.AddWithValue("@id", id);
                });

                if (refund > 0)
                {
                    InsertRefund(connection, id, refund, refundMethod!, "Devolución por rechazo de cotización.", Iso(now));
                }

                InsertEvent(connection, id, "cotizacion_rechazada",
                    refund > 0
                        ? $"Cliente rechazó. Se cobra diagnóstico de {Money.Format(fee)} y se devuelven {Money.Format(refund)}."
                        : $"Cliente rechazó. Se cobra diagnóstico de {Money.Format(fee)}.",
                    Iso(now));
            }

            Database.Commit(connection);
            return GetOrder(id);
        }
        catch
        {
            Database.Rollback(connection);
            throw;
        }
    }

    public HealthInfo GetHealth()
    {
        using var connection = _db.Open();
        var active = Database.ScalarInt(connection,
            "SELECT COUNT(*) FROM orders WHERE status NOT IN ('entregado', 'cancelado');");
        var customers = Database.ScalarInt(connection, "SELECT COUNT(*) FROM customers;");
        var version = typeof(OrderService).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        return new HealthInfo(version, _db.Path, active, customers, null);
    }

    private static IReadOnlyList<RefundRow> GetRefunds(SqliteConnection connection, long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, amount_cents, method, note, created_at
            FROM refunds WHERE order_id = @id ORDER BY created_at, id;
            """;
        command.Parameters.AddWithValue("@id", id);
        var result = new List<RefundRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new RefundRow(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }
        return result;
    }

    private static QuoteRow? GetLatestQuote(SqliteConnection connection, long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, version, total_cents, diagnosis_fee_cents, diagnosis_text,
                   sent_text, sent_at, decision, decided_at, channel, response_text,
                   evidence_path, captured_by, created_at
            FROM quote_versions WHERE order_id = @id ORDER BY version DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new QuoteRow(
            reader.GetInt64(0),
            reader.GetInt32(1),
            reader.GetInt64(2),
            reader.GetInt64(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9),
            reader.GetString(10),
            reader.IsDBNull(11) ? null : reader.GetString(11),
            reader.GetString(12),
            reader.GetString(13));
    }

    private static void InsertQuoteVersion(
        SqliteConnection connection, long orderId, long total, long fee, string diagnosis, string now)
    {
        var version = Database.ScalarInt(connection,
            "SELECT COALESCE(MAX(version), 0) + 1 FROM quote_versions WHERE order_id = @id;",
            cmd => cmd.Parameters.AddWithValue("@id", orderId));
        Database.Exec(connection, """
            INSERT INTO quote_versions
                (order_id, version, total_cents, diagnosis_fee_cents, diagnosis_text,
                 sent_text, sent_at, decision, decided_at, channel, response_text,
                 evidence_path, captured_by, created_at)
            VALUES
                (@order, @version, @total, @fee, @diagnosis,
                 '', NULL, @decision, NULL, NULL, '', NULL, '', @now);
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("@order", orderId);
            cmd.Parameters.AddWithValue("@version", version);
            cmd.Parameters.AddWithValue("@total", total);
            cmd.Parameters.AddWithValue("@fee", fee);
            cmd.Parameters.AddWithValue("@diagnosis", diagnosis);
            cmd.Parameters.AddWithValue("@decision", QuoteDecisions.Pendiente);
            cmd.Parameters.AddWithValue("@now", now);
        });
    }

    private static void InsertRefund(
        SqliteConnection connection, long orderId, long amount, string method, string note, string now)
    {
        Database.Exec(connection, """
            INSERT INTO refunds (order_id, amount_cents, method, note, created_at)
            VALUES (@order, @amount, @method, @note, @now);
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("@order", orderId);
            cmd.Parameters.AddWithValue("@amount", amount);
            cmd.Parameters.AddWithValue("@method", method);
            cmd.Parameters.AddWithValue("@note", note);
            cmd.Parameters.AddWithValue("@now", now);
        });
    }

    private static bool TieneAprobacionVigente(SqliteConnection connection, long orderId, long total)
    {
        var count = Database.ScalarInt(connection, """
            SELECT COUNT(*) FROM quote_versions
            WHERE order_id = @id AND total_cents = @total AND decision = @decision;
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("@id", orderId);
            cmd.Parameters.AddWithValue("@total", total);
            cmd.Parameters.AddWithValue("@decision", QuoteDecisions.Aprobada);
        });
        return count > 0;
    }

    private static string ParseDecisionDate(string? value, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(value)) return Iso(now);
        if (!DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
        {
            throw new ValidationException("La fecha de la respuesta no es válida.");
        }
        return Iso(parsed);
    }

    private const string SummarySelect = """
        SELECT o.id, o.folio, o.status, c.name, c.phone, o.device,
               o.estimate_cents, o.total_cents, o.diagnosis_fee_cents,
               COALESCE(p.paid, 0) - COALESCE(r.refunded, 0) AS paid_cents,
               o.total_cents - (COALESCE(p.paid, 0) - COALESCE(r.refunded, 0)) AS balance_cents,
               o.promised_date, o.technician, o.created_at, o.updated_at, o.delivered_at
        FROM orders o
        JOIN customers c ON c.id = o.customer_id
        LEFT JOIN (SELECT order_id, SUM(amount_cents) AS paid FROM payments GROUP BY order_id) p
               ON p.order_id = o.id
        LEFT JOIN (SELECT order_id, SUM(amount_cents) AS refunded FROM refunds GROUP BY order_id) r
               ON r.order_id = o.id
        """;

    private static IReadOnlyList<OrderSummary> ReadSummaries(SqliteCommand command)
    {
        var result = new List<OrderSummary>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(ReadSummary(reader));
        }
        return result;
    }

    private static OrderSummary ReadSummary(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        reader.GetString(4),
        reader.GetString(5),
        reader.GetInt64(6),
        reader.GetInt64(7),
        reader.GetInt64(8),
        reader.GetInt64(9),
        reader.GetInt64(10),
        reader.IsDBNull(11) ? null : reader.GetString(11),
        reader.GetString(12),
        reader.GetString(13),
        reader.GetString(14),
        reader.IsDBNull(15) ? null : reader.GetString(15));

    private static OrderSummary? GetSummary(SqliteConnection connection, long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = SummarySelect + " WHERE o.id = @id;";
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadSummary(reader) : null;
    }

    private static IReadOnlyList<PaymentRow> GetPayments(SqliteConnection connection, long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, amount_cents, method, kind, created_at
            FROM payments WHERE order_id = @id ORDER BY created_at, id;
            """;
        command.Parameters.AddWithValue("@id", id);
        var result = new List<PaymentRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new PaymentRow(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }
        return result;
    }

    private static IReadOnlyList<EventRow> GetEvents(SqliteConnection connection, long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, type, detail, created_at
            FROM order_events WHERE order_id = @id ORDER BY created_at, id;
            """;
        command.Parameters.AddWithValue("@id", id);
        var result = new List<EventRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new EventRow(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }
        return result;
    }

    private static void InsertPayment(
        SqliteConnection connection, long orderId, long amount, string method, string kind, string now)
    {
        Database.Exec(connection, """
            INSERT INTO payments (order_id, amount_cents, method, kind, created_at)
            VALUES (@order, @amount, @method, @kind, @now);
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("@order", orderId);
            cmd.Parameters.AddWithValue("@amount", amount);
            cmd.Parameters.AddWithValue("@method", method);
            cmd.Parameters.AddWithValue("@kind", kind);
            cmd.Parameters.AddWithValue("@now", now);
        });
    }

    private static void InsertEvent(SqliteConnection connection, long orderId, string type, string detail, string now)
    {
        Database.Exec(connection, """
            INSERT INTO order_events (order_id, type, detail, created_at)
            VALUES (@order, @type, @detail, @now);
            """, cmd =>
        {
            cmd.Parameters.AddWithValue("@order", orderId);
            cmd.Parameters.AddWithValue("@type", type);
            cmd.Parameters.AddWithValue("@detail", detail);
            cmd.Parameters.AddWithValue("@now", now);
        });
    }

    private static void AddRange(SqliteCommand command, string start, string end)
    {
        command.Parameters.AddWithValue("@start", start);
        command.Parameters.AddWithValue("@end", end);
    }

    private static string Texto(string? value, string field, int max, bool requerido = true)
    {
        var text = (value ?? string.Empty).Trim();
        if (requerido && text.Length == 0)
        {
            throw new ValidationException($"{field} es obligatorio.");
        }
        if (text.Length > max)
        {
            throw new ValidationException($"{field} no puede superar {max} caracteres.");
        }
        return text;
    }

    private static string NormalizarTelefono(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length is < 10 or > 15)
        {
            throw new ValidationException("El teléfono debe tener entre 10 y 15 dígitos.");
        }
        return digits;
    }

    private static string? FechaPromesa(string? value, DateOnly hoy)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            throw new ValidationException("La fecha promesa no es válida.");
        }
        if (date < hoy)
        {
            throw new ValidationException("La fecha promesa no puede ser anterior a hoy.");
        }
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static DateOnly ParseDate(string value)
    {
        if (!DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            throw new ValidationException("La fecha no es válida.");
        }
        return date;
    }

    private static string Iso(DateTime value) => value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
}

public static class Money
{
    public static string Format(long cents) =>
        "$" + (cents / 100m).ToString("N2", CultureInfo.InvariantCulture);
}
