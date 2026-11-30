using SistemaMaestro.Core.Health;
using TallerService.Data;
using TallerService.Services;

namespace TallerService.Tests;

public sealed class HealthReportServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly Database _db;
    private readonly LicenseService _licenses;
    private readonly BackupService _backups;
    private readonly HealthReportService _health;

    public HealthReportServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "taller-health-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _db = new Database(Path.Combine(_directory, "taller.db"));
        _db.Initialize();
        _licenses = new LicenseService(
            Path.Combine(_directory, "licencia.sml"),
            Path.Combine(_directory, "licencia-estado.json"),
            publicKeyPem: string.Empty,
            () => new DateTime(2026, 11, 30, 10, 0, 0));
        _backups = new BackupService(_db, Path.Combine(_directory, "backups"));
        _health = new HealthReportService(
            _db,
            _licenses,
            _backups,
            Path.Combine(_directory, "health.json"),
            Path.Combine(_directory, "publicado"));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_directory, true); } catch { }
    }

    [Fact]
    public void EscribeReporteConLicenciaYRespaldo()
    {
        _backups.Create();

        var report = _health.Write();
        var read = HealthCodec.ReadFile(Path.Combine(_directory, "health.json"));

        Assert.True(read.IsValid, read.Error);
        Assert.Equal("taller", report.Product);
        Assert.Equal(Database.SchemaVersion, report.SchemaVersion);
        Assert.NotNull(report.LastBackup);
        Assert.Equal(64, report.LastBackup!.Sha256.Length);
        Assert.True(report.LastBackup.Verified);
        Assert.Equal("Trial", report.License!.Level);
        Assert.Contains(report.Warnings, w => w.Contains("llave", StringComparison.OrdinalIgnoreCase));
        Assert.True(File.Exists(Path.Combine(_directory, "publicado", "taller.json")));
    }

    [Fact]
    public void SinRespaldo_ReportaAviso()
    {
        var report = _health.Write();

        Assert.Null(report.LastBackup);
        Assert.Contains(report.Warnings, w => w.Contains("respaldo", StringComparison.OrdinalIgnoreCase));
    }
}
