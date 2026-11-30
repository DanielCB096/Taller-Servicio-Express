using SistemaMaestro.Core.Health;
using TallerService.Data;

namespace TallerService.Services;

/// <summary>
/// Escribe health.json junto a la base con versión, esquema, licencia y último
/// respaldo. Es el contrato que usarán soporte y el futuro panel del dueño.
/// </summary>
public sealed class HealthReportService
{
    private readonly Database _db;
    private readonly LicenseService _licenses;
    private readonly BackupService _backups;
    private readonly string _path;

    public HealthReportService(
        Database db,
        LicenseService licenses,
        BackupService backups,
        string path)
    {
        _db = db;
        _licenses = licenses;
        _backups = backups;
        _path = path;
    }

    public HealthReport Write()
    {
        var license = _licenses.GetInfo();
        var warnings = new List<string>();

        BackupSummary? backup = null;
        var latest = _backups.Latest();
        if (latest is not null && File.Exists(latest.Path))
        {
            var created = DateTimeOffset.TryParse(latest.CreatedAt, out var parsed)
                ? parsed
                : DateTimeOffset.Now;
            backup = HealthCodec.DescribeBackup(latest.Path, verified: true, created);
        }
        else
        {
            warnings.Add("Todavía no hay un respaldo.");
        }

        if (license.Status.ShowWarning)
        {
            warnings.Add(license.Status.Detail);
        }
        if (!license.PublicKeyConfigured)
        {
            warnings.Add("No se encontró la llave pública de Taller.");
        }

        var report = new HealthReport
        {
            Product = "taller",
            AppVersion = typeof(HealthReportService).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
            SchemaVersion = Database.SchemaVersion,
            GeneratedAt = DateTimeOffset.Now,
            License = LicenseSummary.FromStatus(license.Status),
            LastBackup = backup,
            Warnings = warnings,
        };

        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_path, HealthCodec.Create(report));
        return report;
    }
}
