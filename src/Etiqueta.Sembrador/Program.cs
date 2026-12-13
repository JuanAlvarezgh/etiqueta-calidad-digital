using Etiqueta.Infraestructura;
using Etiqueta.Sembrador;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Sembrador de datos sintéticos. Uso:
//   dotnet run --project src/Etiqueta.Sembrador -- --dias 60 --semilla 42
// Con CLAVE_PRUEBAS en el entorno, los usuarios quedan con esa contraseña en vez de una nueva.
// Con --solo-secuencial true solo carga el secuencial del día (ver abajo).
// La cadena de conexión sale de ConnectionStrings__Etiqueta o, si no está, de la de desarrollo.
var configuracion = new ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:Etiqueta"] = "Host=localhost;Port=5432;Database=etiqueta;Username=etiqueta;Password=solo_desarrollo",
        ["dias"] = "60",
        ["semilla"] = "42",
    })
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

var servicios = new ServiceCollection()
    .AddLogging(l => l.AddConsole().SetMinimumLevel(LogLevel.Warning))
    .AddSingleton(TimeProvider.System)
    .AgregarInfraestructura(configuracion);

await using var proveedor = servicios.BuildServiceProvider();
await using var alcance = proveedor.CreateAsyncScope();
var contexto = alcance.ServiceProvider.GetRequiredService<ContextoEtiqueta>();
await contexto.Database.MigrateAsync();
await CatalogosIniciales.SembrarAsync(contexto);

// Con --solo-secuencial true se carga únicamente el secuencial de un día (hoy, o --fecha 2026-10-27), para que
// base rodante pueda asignar tarjetas en una demostración. No toca usuarios, contraseñas, tarjetas ni la historia.
if (configuracion.GetValue("solo-secuencial", false))
{
    var dia = configuracion.GetValue<DateOnly?>("fecha")
        ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Bogota")).DateTime);
    if (await contexto.Carros.AnyAsync(c => c.FechaProgramada == dia))
        Console.WriteLine($"Ya hay secuencial cargado para el {dia:yyyy-MM-dd}: no se toca.");
    else
        await PlanDelTurno.SembrarSecuenciaAsync(contexto, dia, configuracion.GetValue<int>("semilla"));
    return;
}

// Con --invitados N se preparan N cuentas cortas de operario y las tarjetas físicas para una prueba en vivo
// (ver Invitados.cs). --fecha y --hora-asignacion fijan el día del secuencial y la hora de base rodante.
// Con --liberar-ocupadas true se reutilizan tarjetas físicas que quedaron en carros de pruebas anteriores.
if (configuracion.GetValue<int?>("invitados") is { } invitados)
{
    var dia = configuracion.GetValue<DateOnly?>("fecha")
        ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Bogota")).DateTime);
    var hora = configuracion.GetValue<DateTimeOffset?>("hora-asignacion") ?? DateTimeOffset.UtcNow;
    await Invitados.PrepararAsync(contexto, alcance.ServiceProvider.GetRequiredService<UserManager<UsuarioPlanta>>(), dia, hora,
        invitados, configuracion.GetValue("liberar-ocupadas", false),
        Path.Combine(BuscarRaizDelRepo(), "documentos", "invitados.md"), configuracion.GetValue<int>("semilla"));
    return;
}

var chips = await PlanDelTurno.LeerChipsAsync(contexto);

var raiz = BuscarRaizDelRepo();
await Usuarios.SembrarAsync(alcance.ServiceProvider.GetRequiredService<UserManager<UsuarioPlanta>>(),
    Path.Combine(raiz, "documentos", "usuarios-prueba.md"), configuracion["CLAVE_PRUEBAS"]);

var semilla = configuracion.GetValue<int>("semilla");
var ahora = configuracion.GetValue<DateTimeOffset?>("ahora") ?? DateTimeOffset.UtcNow;
var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora, TimeZoneInfo.FindSystemTimeZoneById("America/Bogota")).DateTime);

// Por defecto se rehace la historia completa hasta «ahora», para que el tablero y la demo tengan datos.
// Con --historia false solo se completan tarjetas y la secuencia del turno, sin borrar nada.
if (configuracion.GetValue("historia", true))
{
    var reloj = System.Diagnostics.Stopwatch.StartNew();
    await Historia.SembrarAsync(contexto, alcance.ServiceProvider.GetRequiredService<UserManager<UsuarioPlanta>>(),
        semilla, configuracion.GetValue<int>("dias"), ahora);
    Console.WriteLine($"Listo en {reloj.Elapsed.TotalSeconds:N0} s.");
}
else
{
    await PlanDelTurno.SembrarTarjetasAsync(contexto);
    if (!await contexto.Carros.AnyAsync(c => c.Ubicacion == Etiqueta.Dominio.UbicacionCarro.BaseRodante && c.TarjetaActual == null))
        await PlanDelTurno.SembrarSecuenciaAsync(contexto, hoy, semilla);
}
await PlanDelTurno.SembrarTarjetasFisicasAsync(contexto);
await PlanDelTurno.RestaurarChipsAsync(contexto, chips);

static string BuscarRaizDelRepo()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "EtiquetaCalidad.slnx"))) dir = dir.Parent;
    return dir?.FullName ?? Directory.GetCurrentDirectory();
}
