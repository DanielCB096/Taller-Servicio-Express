using System.Security.Cryptography;
using SistemaMaestro.Core.Licensing;
using TallerService.Services;

namespace TallerService.Tests;

public sealed class LicenseServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly RSA _rsa;
    private readonly string _publicKey;
    private readonly string _licensePath;
    private readonly string _statePath;
    private static readonly DateOnly Hoy = new(2026, 11, 30);

    public LicenseServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "taller-license-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _licensePath = Path.Combine(_directory, "licencia.sml");
        _statePath = Path.Combine(_directory, "licencia-estado.json");
        _rsa = RSA.Create(3072);
        _publicKey = _rsa.ExportSubjectPublicKeyInfoPem();
    }

    public void Dispose() => _rsa.Dispose();

    private LicenseService Servicio(DateOnly? hoy = null, string? publicKey = null) =>
        new(_licensePath, _statePath, publicKey ?? _publicKey,
            () => (hoy ?? Hoy).ToDateTime(TimeOnly.MinValue));

    private string Licencia(string product = "taller", DateOnly? supportUntil = null)
    {
        var payload = new LicensePayload
        {
            Product = product,
            Customer = "Taller La Esquina",
            LicenseId = "T-001",
            Issued = new DateOnly(2026, 11, 30),
            Seats = 1,
            SupportUntil = supportUntil ?? new DateOnly(2027, 11, 30),
            Features = ["taller"],
        };
        return LicenseCodec.Create(payload, _rsa.ExportRSAPrivateKeyPem());
    }

    [Fact]
    public void SinLicencia_IniciaPruebaDe30Dias()
    {
        var info = Servicio().GetInfo();

        Assert.Equal(LicenseLevel.Trial, info.Status.Level);
        Assert.Equal(30, info.Status.TrialDaysRemaining);
        Assert.True(File.Exists(_statePath));
        Assert.True(info.PublicKeyConfigured);
    }

    [Fact]
    public void PruebaPersisteEntreDias()
    {
        Servicio(Hoy).GetInfo();
        var info = Servicio(Hoy.AddDays(10)).GetInfo();

        Assert.Equal(LicenseLevel.Trial, info.Status.Level);
        Assert.Equal(20, info.Status.TrialDaysRemaining);
    }

    [Fact]
    public void ImportarLicenciaValida_LaActiva()
    {
        var info = Servicio().Import(Licencia());

        Assert.True(info.LicenseFileExists);
        Assert.Equal(LicenseLevel.Licensed, info.Status.Level);
        Assert.False(info.Status.ShowWarning);
        Assert.Equal("Taller La Esquina", info.Status.Customer);
    }

    [Fact]
    public void ImportarLicenciaDeOtroProducto_Falla()
    {
        var ex = Assert.Throws<ValidationException>(() => Servicio().Import(Licencia("posale")));
        Assert.Contains("posale", ex.Message);
        Assert.False(File.Exists(_licensePath));
    }

    [Fact]
    public void SoporteVencido_MuestraAvisoSinBloquear()
    {
        var info = Servicio().Import(Licencia(supportUntil: Hoy.AddDays(-1)));

        Assert.Equal(LicenseLevel.SupportExpired, info.Status.Level);
        Assert.True(info.Status.ShowWarning);
        Assert.True(info.Status.HasLicense);
    }

    [Fact]
    public void SinLlavePublica_NoActivaLaLicencia()
    {
        File.WriteAllText(_licensePath, Licencia());

        var info = Servicio(publicKey: string.Empty).GetInfo();

        Assert.False(info.PublicKeyConfigured);
        Assert.Equal(LicenseLevel.Invalid, info.Status.Level);
        Assert.True(info.Status.ShowWarning);
    }

    [Fact]
    public void EstadoCorrupto_ReiniciaLaPrueba()
    {
        File.WriteAllText(_statePath, "{roto");

        var info = Servicio().GetInfo();

        Assert.Equal(LicenseLevel.Trial, info.Status.Level);
        Assert.Equal(30, info.Status.TrialDaysRemaining);
    }
}
