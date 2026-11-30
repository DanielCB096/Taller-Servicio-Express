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
