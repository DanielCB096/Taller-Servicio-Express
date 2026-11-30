using Microsoft.Data.Sqlite;

namespace TallerService.Data;

/// <summary>
/// Acceso a SQLite con WAL, una conexión por operación y migraciones simples.
/// El dinero se guarda en centavos enteros.
/// </summary>
public sealed class Database
{
    public const int SchemaVersion = 2;

    public Database(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
    }

    public string Path { get; }

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = Path,
        Pooling = false,
        ForeignKeys = true,
    }.ToString();

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        Exec(connection, "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000; PRAGMA synchronous = NORMAL;");
        return connection;
    }

    public void Initialize()
    {
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var connection = Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA journal_mode = WAL;";
            command.ExecuteScalar();
        }

        Migrate(connection);
    }

    public void BackupTo(string destinationPath)
    {
        var directory = System.IO.Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var source = Open();
        using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Pooling = false,
        }.ToString());
        destination.Open();
        source.BackupDatabase(destination);
    }

    private static void Migrate(SqliteConnection connection)
    {
        Exec(connection, "CREATE TABLE IF NOT EXISTS schema_version (version INTEGER NOT NULL);");

        var version = ScalarInt(connection, "SELECT COALESCE(MAX(version), 0) FROM schema_version;");
        if (version >= SchemaVersion)
        {
            return;
        }

        BeginImmediate(connection);
        try
        {
            if (version < 1)
            {
                Exec(connection, """
                    CREATE TABLE customers (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        name TEXT NOT NULL,
                        phone TEXT NOT NULL,
                        phone_digits TEXT NOT NULL,
                        notes TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE UNIQUE INDEX idx_customers_phone ON customers(phone_digits);

                    CREATE TABLE orders (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        folio TEXT UNIQUE,
                        customer_id INTEGER NOT NULL REFERENCES customers(id),
                        device TEXT NOT NULL,
                        accessories TEXT NOT NULL DEFAULT '',
                        issue TEXT NOT NULL,
                        diagnosis TEXT NOT NULL DEFAULT '',
                        status TEXT NOT NULL,
                        estimate_cents INTEGER NOT NULL DEFAULT 0,
                        total_cents INTEGER NOT NULL DEFAULT 0,
                        promised_date TEXT NULL,
                        technician TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL,
                        updated_at TEXT NOT NULL,
                        delivered_at TEXT NULL,
                        CHECK (estimate_cents >= 0),
                        CHECK (total_cents >= 0)
                    );
                    CREATE INDEX idx_orders_status ON orders(status);
                    CREATE INDEX idx_orders_created ON orders(created_at);
                    CREATE INDEX idx_orders_customer ON orders(customer_id);

                    CREATE TABLE payments (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
                        amount_cents INTEGER NOT NULL CHECK (amount_cents > 0),
                        method TEXT NOT NULL,
                        kind TEXT NOT NULL,
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_payments_order ON payments(order_id);
                    CREATE INDEX idx_payments_created ON payments(created_at);

                    CREATE TABLE order_events (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
                        type TEXT NOT NULL,
                        detail TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_events_order ON order_events(order_id);
                    """);
            }

            if (version < 2)
            {
                Exec(connection, "ALTER TABLE orders ADD COLUMN diagnosis_fee_cents INTEGER NOT NULL DEFAULT 0;");
                Exec(connection, """
                    CREATE TABLE quote_versions (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
                        version INTEGER NOT NULL,
                        total_cents INTEGER NOT NULL,
                        diagnosis_fee_cents INTEGER NOT NULL,
                        diagnosis_text TEXT NOT NULL DEFAULT '',
                        sent_text TEXT NOT NULL DEFAULT '',
                        sent_at TEXT NULL,
                        decision TEXT NOT NULL DEFAULT 'pendiente',
                        decided_at TEXT NULL,
                        channel TEXT NULL,
                        response_text TEXT NOT NULL DEFAULT '',
                        evidence_path TEXT NULL,
                        captured_by TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL,
                        UNIQUE(order_id, version)
                    );
                    CREATE INDEX idx_quote_order ON quote_versions(order_id);

                    CREATE TABLE refunds (
                        id INTEGER PRIMARY KEY AUTOINCREMENT,
                        order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
                        amount_cents INTEGER NOT NULL CHECK (amount_cents > 0),
                        method TEXT NOT NULL,
                        note TEXT NOT NULL DEFAULT '',
                        created_at TEXT NOT NULL
                    );
                    CREATE INDEX idx_refunds_order ON refunds(order_id);
                    CREATE INDEX idx_refunds_created ON refunds(created_at);
                    """);
            }

            Exec(connection, $"INSERT INTO schema_version (version) VALUES ({SchemaVersion});");
            Commit(connection);
        }
        catch
        {
            Rollback(connection);
            throw;
        }
    }

    public static void BeginImmediate(SqliteConnection connection) => Exec(connection, "BEGIN IMMEDIATE;");
    public static void Commit(SqliteConnection connection) => Exec(connection, "COMMIT;");

    public static void Rollback(SqliteConnection connection)
    {
        try
        {
            Exec(connection, "ROLLBACK;");
        }
        catch
        {
            // La transacción ya pudo haberse cerrado.
        }
    }

    public static void Exec(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        command.ExecuteNonQuery();
    }

    public static long ScalarLong(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? 0 : Convert.ToInt64(value);
    }

    public static int ScalarInt(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        return (int)ScalarLong(connection, sql, configure);
    }

    public static string? ScalarText(SqliteConnection connection, string sql, Action<SqliteCommand>? configure = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);
        var value = command.ExecuteScalar();
        return value is null or DBNull ? null : Convert.ToString(value);
    }
}
