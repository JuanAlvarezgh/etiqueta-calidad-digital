using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Etiqueta.Api.Administracion;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Garantia;
using Etiqueta.Api.Linea;
using Etiqueta.Api.Secuencial;
using Etiqueta.Api.Sesion;
using Etiqueta.Api.Tablero;
using Etiqueta.Api.Tarjetas;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((contexto, configuracion) => configuracion
    .ReadFrom.Configuration(contexto.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AgregarInfraestructura(builder.Configuration);
builder.Services.AddScoped<IServicioSesion, ServicioSesionIdentity>();
builder.Services.AddScoped<RegistroSesiones>();
builder.Services.AddScoped<Ejecutor>();
builder.Services.AddScoped<ServicioTablero>();
builder.Services.AddScoped<ServicioLotes>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<INotificador, NotificadorSignalR>();
builder.Services.AddSignalR();
// Los estados viajan como texto («Pendiente», «Soldadura»), no como números: el contrato se lee solo.
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});

// La app instalada (Android y iPhone) trae la interfaz dentro del celular y habla con esta API desde otro
// origen: https://localhost en Android y capacitor://localhost en iPhone. Solo esos orígenes pueden usar la
// sesión desde afuera; la cabecera X-Etiqueta sigue siendo obligatoria para todo lo que modifica datos.
var appNativa = builder.Configuration.GetValue("AppNativa:Habilitada", false);
var origenesApp = builder.Configuration.GetSection("AppNativa:Origenes").Get<string[]>() ?? ["https://localhost", "capacitor://localhost"];
builder.Services.AddCors(o => o.AddPolicy("app", p => p.WithOrigins(origenesApp).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "etiqueta.sesion";
    o.Cookie.HttpOnly = true;
    // Con la app instalada la cookie tiene que viajar entre orígenes: SameSite=None, que exige HTTPS.
    // Sin la app, Strict. En Azure la cookie viaja solo por HTTPS; en desarrollo se permite HTTP local.
    o.Cookie.SameSite = appNativa ? SameSiteMode.None : SameSiteMode.Strict;
    o.Cookie.SecurePolicy = appNativa || builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    o.SlidingExpiration = false;
    o.Events = new CookieAuthenticationEvents
    {
        // Es una API: sin sesión responde 401 y sin permiso 403, nunca redirige.
        OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; },
        OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; },
        // La sesión firma solo durante su turno y mientras siga abierta: al cambiar de turno, o si
        // administración la cerró, deja de servir y la persona vuelve a la pantalla de ingreso.
        OnValidatePrincipal = async c =>
        {
            var servicios = c.HttpContext.RequestServices;
            var turnoAhora = Reclamos.ValorTurno(Turnos.En(servicios.GetRequiredService<TimeProvider>().GetUtcNow()));
            var abierta = Guid.TryParse(c.Principal?.FindFirst(Reclamos.Sesion)?.Value, out var sesion)
                && await servicios.GetRequiredService<RegistroSesiones>().AbiertaAsync(sesion);
            if (c.Principal?.FindFirst(Reclamos.Turno)?.Value != turnoAhora || !abierta)
            {
                c.RejectPrincipal();
                await c.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            }
        },
    };
});
builder.Services.AddAuthorization();

// Límite de intentos de entrada por dirección IP, contra ataques de diccionario desde afuera.
// En la planta muchas personas salen por la misma IP y entran juntas al cambio de turno: por eso el
// límite es amplio. La protección por cuenta la da el bloqueo de Identity (5 intentos fallidos).
var ingresosPorMinuto = builder.Configuration.GetValue("Seguridad:IngresosPorMinutoPorIp", 120);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ingreso", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = ingresosPorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorErrores>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<ContextoEtiqueta>("base");

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Base:MigrarAlArrancar"))
{
    using var alcance = app.Services.CreateScope();
    var db = alcance.ServiceProvider.GetRequiredService<ContextoEtiqueta>();
    await db.Database.MigrateAsync();
    await CatalogosIniciales.SembrarAsync(db);
}

// App Service termina el HTTPS antes de la API: se confía en sus cabeceras X-Forwarded-*.
var reenvio = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
reenvio.KnownIPNetworks.Clear();
reenvio.KnownProxies.Clear();
app.UseForwardedHeaders(reenvio);
if (app.Environment.IsProduction()) app.UseHsts();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (http, siguiente) =>
{
    var h = http.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "same-origin";
    h["Permissions-Policy"] = "camera=(self), geolocation=()";
    await siguiente();
});
app.UseSerilogRequestLogging();
app.UseDefaultFiles();
// Cloudflare guarda en caché los .js por horas: si sw.js o index.html quedan guardados, los navegadores nunca
// se enteran de una web nueva. Esos van sin caché; lo de /assets lleva el hash en el nombre y puede quedarse.
var archivosWeb = new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
};
app.UseStaticFiles(archivosWeb);
// El APK de Android se descarga desde la misma web (/descargar), pero vive fuera de wwwroot: wwwroot viaja
// dentro de la app y el APK terminaría empacado dentro del siguiente APK. Sin caché, para que baje la última versión.
var carpetaDescargas = builder.Configuration["Descargas:Carpeta"] ?? Path.Combine(app.Environment.ContentRootPath, "descargas");
Directory.CreateDirectory(carpetaDescargas);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(carpetaDescargas),
    RequestPath = "/descargas",
    ContentTypeProvider = new FileExtensionContentTypeProvider(new Dictionary<string, string> { [".apk"] = "application/vnd.android.package-archive" }),
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache",
});
app.UseCors("app");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseMiddleware<CabeceraPropia>();
app.UseMiddleware<ClaveTemporal>();

app.MapOpenApi();
app.MapHealthChecks("/salud");
// Versión del APK publicado en /descargas (la escribe infra/publicar-apk.ps1). La app de Android la compara
// con la suya al abrir y avisa si hay una nueva. Pública, como la página de descarga.
app.MapGet("/api/version", () =>
    {
        var archivo = Path.Combine(carpetaDescargas, "version.json");
        return File.Exists(archivo) ? Results.Text(File.ReadAllText(archivo), "application/json") : Results.NotFound();
    })
    .AllowAnonymous().WithTags("version").WithName("VersionApp").ExcludeFromDescription();

var api = app.MapGroup("/api");
api.MapearSesion();
api.MapearTarjetas();
api.MapearCarros();
api.MapearLinea();
api.MapearRecursos();
api.MapearReglas();
api.MapearTablero();
api.MapearSecuencial();
api.MapearActividad();
api.MapearGarantia();
api.MapearCatalogos();
api.MapearAdministracion();
app.MapHub<HubPlanta>("/hub/planta");

app.MapFallbackToFile("index.html", archivosWeb);

app.Run();

public partial class Program;
