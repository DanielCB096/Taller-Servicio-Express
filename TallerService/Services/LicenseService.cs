using System.Text.Json;
using SistemaMaestro.Core.Licensing;

namespace TallerService.Services;

public sealed record LicenseInfo(
    LicenseStatus Status,
    bool LicenseFileExists,
    string LicensePath,
    bool PublicKeyConfigured);

/// <summary>
/// Lee la licencia de Taller y calcula el aviso. Nunca bloquea la operación.
/// El estado de la prueba se guarda junto a la base.
/// </summary>
public sealed class LicenseService
{
    private readonly string _licensePath;
    private readonly string _statePath;
    private readonly string _publicKeyPem;
    private readonly Func<DateTime> _now;

    public LicenseService(
        string licensePath,
        string statePath,
        string publicKeyPem,
        Func<DateTime>? now = null)
    {
        _licensePath = licensePath;
        _statePath = statePath;
        _publicKeyPem = publicKeyPem;
        _now = now ?? (() => DateTime.Now);
    }

    public LicenseInfo GetInfo()
    {
        var exists = File.Exists(_licensePath);
        var verification = new LicenseVerification(false, null, "No hay licencia.");
        if (exists)
        {
            try
            {
                verification = LicenseCodec.Verify(
                    File.ReadAllText(_licensePath), _publicKeyPem, "taller");
            }
            catch (IOException)
            {
                verification = new LicenseVerification(false, null, "No se pudo leer la licencia.");
            }
        }

        var today = DateOnly.FromDateTime(_now());
        var firstRun = ReadOrCreateFirstRun(today);
        // Si hay archivo pero no se pudo verificar, se muestra inválida, no prueba.
        var evaluated = verification.License ?? (exists ? new LicensePayload() : null);
        var status = LicenseEvaluator.Evaluate(
            evaluated,
            verification.IsValid,
            firstRun,
            today);

        return new LicenseInfo(
            status,
            exists,
            _licensePath,
            !string.IsNullOrWhiteSpace(_publicKeyPem));
    }

    public LicenseInfo Import(string content)
    {
        var verification = LicenseCodec.Verify(content, _publicKeyPem, "taller");
        if (!verification.IsValid)
        {
            throw new ValidationException(verification.Error);
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(_licensePath));
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        var temporary = _licensePath + ".tmp";
        File.WriteAllText(temporary, content);
        File.Move(temporary, _licensePath, overwrite: true);

        return GetInfo();
    }

    private DateOnly ReadOrCreateFirstRun(DateOnly today)
    {
        try
        {
            if (File.Exists(_statePath))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(_statePath));
                if (document.RootElement.TryGetProperty("firstRun", out var value) &&
                    DateOnly.TryParse(value.GetString(), out var firstRun))
                {
                    return firstRun;
                }
            }
        }
        catch (JsonException)
        {
            // Estado corrupto: se reinicia la prueba.
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(_statePath));
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(_statePath, JsonSerializer.Serialize(new { firstRun = today.ToString("yyyy-MM-dd") }));
        return today;
    }
}
