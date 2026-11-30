using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using TallerService.Api;
using TallerService.Data;
using TallerService.Services;

var builder = WebApplication.CreateBuilder(args);

var configuredPath = builder.Configuration["Taller:DatabasePath"];
var dataDirectory = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "TallerService");
var databasePath = string.IsNullOrWhiteSpace(configuredPath)
    ? Path.Combine(dataDirectory, "taller.db")
    : configuredPath;

builder.WebHost.UseUrls(builder.Configuration["Taller:Urls"] ?? "http://127.0.0.1:5180");

builder.Services.AddSingleton(new Database(databasePath));
builder.Services.AddSingleton<OrderService>();
var licenseDirectory = Path.GetDirectoryName(databasePath)!;
var licensePath = builder.Configuration["Taller:LicensePath"]
    ?? Path.Combine(licenseDirectory, "licencia.sml");
var licenseStatePath = builder.Configuration["Taller:LicenseStatePath"]
    ?? Path.Combine(licenseDirectory, "licencia-estado.json");
var publicKeyPath = builder.Configuration["Taller:PublicKeyPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "licencia-publica.pem");
var publicKey = File.Exists(publicKeyPath) ? File.ReadAllText(publicKeyPath) : string.Empty;
builder.Services.AddSingleton(new LicenseService(licensePath, licenseStatePath, publicKey));

var healthPath = builder.Configuration["Taller:HealthPath"]
    ?? Path.Combine(licenseDirectory, "health.json");
var healthPublishDirectory = builder.Configuration["Taller:HealthPublishDirectory"]
    ?? SistemaMaestro.Core.Health.HealthPublisher.DefaultDirectory;
builder.Services.AddSingleton(provider => new HealthReportService(
    provider.GetRequiredService<Database>(),
    provider.GetRequiredService<LicenseService>(),
    provider.GetRequiredService<BackupService>(),
    healthPath,
    healthPublishDirectory));

builder.Services.AddSingleton<BackupService>(provider =>
{
    var database = provider.GetRequiredService<Database>();
    var backupDirectory = builder.Configuration["Taller:BackupDirectory"];
    return new BackupService(
        database,
        string.IsNullOrWhiteSpace(backupDirectory)
            ? Path.Combine(Path.GetDirectoryName(database.Path)!, "backups")
            : backupDirectory);
});
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

var app = builder.Build();

var database = app.Services.GetRequiredService<Database>();
database.Initialize();

var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TallerService");
logger.LogInformation("Base de datos: {Path}", database.Path);

var backups = app.Services.GetRequiredService<BackupService>();
if (File.Exists(database.Path) && new FileInfo(database.Path).Length > 0)
{
    try
    {
        var backup = backups.Create();
        logger.LogInformation("Copia de arranque: {Path}", backup.Path);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "No se pudo crear la copia de arranque.");
    }
}

try
{
    app.Services.GetRequiredService<HealthReportService>().Write();
}
catch (Exception ex)
{
    logger.LogWarning(ex, "No se pudo escribir el reporte de salud.");
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        var (status, message) = exception switch
        {
            ValidationException validation => (StatusCodes.Status400BadRequest, validation.Message),
            NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Message),
            _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error inesperado."),
        };

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { error = message });
    });
});

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

ApiEndpoints.Map(app);

app.Run();

public partial class Program;
