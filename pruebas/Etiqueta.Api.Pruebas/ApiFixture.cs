using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace Etiqueta.Api.Pruebas;

// Levanta la API completa contra un PostgreSQL 17 real en Docker, con un reloj que las pruebas mueven.
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Contrasena = "prueba-segura-123";
    private static readonly TimeSpan Bogota = TimeSpan.FromHours(-5);

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    public RelojDePrueba Reloj { get; } = new(new DateTimeOffset(2026, 10, 20, 18, 55, 0, Bogota));

    public void PonerHora(int hora, int minuto, int dia = 20) =>
        Reloj.Ahora = new DateTimeOffset(2026, 10, dia, hora, minuto, 0, Bogota);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Pruebas");
        builder.UseSetting("ConnectionStrings:Etiqueta", postgres.GetConnectionString());
        builder.UseSetting("Base:MigrarAlArrancar", "true");
        builder.UseSetting("Seguridad:IngresosPorMinutoPorIp", "10000");
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Reloj)));
    }

    // El reloj de las pruebas vive en octubre de 2026 y la cookie vence al final de ese turno: con el reloj real
    // del equipo ya estaría vencida y el cliente no la mandaría. Se guarda sin vencimiento; el fin de la sesión
    // lo sigue decidiendo el servidor con su reloj (eso es lo que prueban las pruebas de sesión).
    public HttpClient Cliente()
    {
        var cliente = CreateDefaultClient(new Uri("http://localhost"), new CookieContainerHandler(), new CookieSinVencimiento());
        cliente.DefaultRequestHeaders.Add("X-Etiqueta", "1");
        return cliente;
    }

    private sealed class CookieSinVencimiento : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken cancelar)
        {
            var respuesta = await base.SendAsync(peticion, cancelar);
            if (respuesta.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                var limpias = cookies.Select(c => string.Join(';', c.Split(';')
                    .Where(parte => !parte.TrimStart().StartsWith("expires=", StringComparison.OrdinalIgnoreCase)
                        && !parte.TrimStart().StartsWith("max-age=", StringComparison.OrdinalIgnoreCase)))).ToList();
                respuesta.Headers.Remove("Set-Cookie");
                respuesta.Headers.Add("Set-Cookie", limpias);
            }
            return respuesta;
        }
    }

    public async Task CrearUsuarioAsync(string usuario, string nombre, string iniciales, Rol rol, BaseLinea? base_ = null, string? puesto = null)
    {
        using var alcance = Services.CreateScope();
        var usuarios = alcance.ServiceProvider.GetRequiredService<UserManager<UsuarioPlanta>>();
        if (await usuarios.FindByNameAsync(usuario) is not null) return;
        var r = await usuarios.CreateAsync(new UsuarioPlanta
        {
            Id = Guid.CreateVersion7(), UserName = usuario, Nombre = nombre, Iniciales = iniciales, Rol = rol, Base = base_, Puesto = puesto,
        }, Contrasena);
        if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    // Entra con la cuenta indicada y devuelve un cliente con su cookie: un cliente por persona.
    public async Task<HttpClient> EntrarComoAsync(string usuario)
    {
        var cliente = Cliente();
        var r = await cliente.PostAsJsonAsync("/api/sesion", new { usuario, contrasena = Contrasena, idioma = "es", dispositivo = "prueba" });
        r.EnsureSuccessStatusCode();
        return cliente;
    }

    public async Task CrearPersonalAsync()
    {
        await CrearUsuarioAsync("atorres", "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante");
        await CrearUsuarioAsync("jperez", "J. Pérez", "JP", Rol.Operario, BaseLinea.Soldadura, "puesto 3");
        await CrearUsuarioAsync("mcastro", "M. Castro", "MC", Rol.Inspector, BaseLinea.Soldadura);
        await CrearUsuarioAsync("rgomez", "R. Gómez", "RG", Rol.Recuperador, BaseLinea.Soldadura, "R-S1");
        await CrearUsuarioAsync("parango", "P. Arango", "PA", Rol.Inspector, BaseLinea.Madc);
        await CrearUsuarioAsync("dmesa", "D. Mesa", "DM", Rol.ControlFinal, BaseLinea.ControlesFinales);
        await CrearUsuarioAsync("lrios", "L. Ríos", "LR", Rol.Recuperador, BaseLinea.Madc, "R-M");
        await CrearUsuarioAsync("svelez", "S. Vélez", "SV", Rol.PagadorFinal, BaseLinea.Madc);
        await CrearUsuarioAsync("supervision.turno", "Supervisión", "ST", Rol.Supervisor);
        await CrearUsuarioAsync("cmejia", "C. Mejía", "CM", Rol.Garantia);
    }

    private static int siguiente = 100;

    // Un carro nuevo para cada prueba, con su tarjeta, para que las pruebas no se estorben entre sí.
    public async Task<(string Cabina, string Tarjeta)> CrearCarroAsync(bool conTarjeta = true, Func<Carro, Carro>? preparar = null)
    {
        var n = Interlocked.Increment(ref siguiente);
        // Secuencias separadas de a mil: el secuencial que cargan otras pruebas sigue con «la última + 1» y no las alcanza.
        var secuencia = 7_000_000 + n * 1000;
        var cabina = secuencia.ToString();
        var tarjeta = $"T-{n:D4}";
        var carro = new Carro(cabina, $"9FBAS{n:D12}", "Kwid", "Gris Estrella", secuencia, $"OF{n}", new DateOnly(2026, 10, 20));
        var t = new Tarjeta(tarjeta, null);
        if (conTarjeta)
        {
            var preparador = new Usuario(Guid.NewGuid(), "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante");
            carro.AsignarTarjeta(tarjeta, preparador, Reloj.Ahora);
            t.Asignar(cabina, Reloj.Ahora);
        }
        if (preparar is not null) carro = preparar(carro);

        using var alcance = Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<ContextoEtiqueta>();
        db.Carros.Add(carro);
        db.Tarjetas.Add(t);
        await db.SaveChangesAsync();
        return (cabina, tarjeta);
    }

    public async Task<T> EnLaBaseAsync<T>(Func<ContextoEtiqueta, Task<T>> consulta)
    {
        using var alcance = Services.CreateScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<ContextoEtiqueta>());
    }

    public async ValueTask InitializeAsync() => await postgres.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await postgres.DisposeAsync();
    }

    Task IAsyncLifetime.InitializeAsync() => InitializeAsync().AsTask();
    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();
}

// Reloj que las pruebas mueven a voluntad, hacia adelante o hacia atrás.
public sealed class RelojDePrueba(DateTimeOffset inicio) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = inicio;
    public override DateTimeOffset GetUtcNow() => Ahora.ToUniversalTime();
}
