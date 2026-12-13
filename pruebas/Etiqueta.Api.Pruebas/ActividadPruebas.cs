using System.Net;
using System.Net.Http.Json;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Sesion;
using Etiqueta.Api.Tablero;

namespace Etiqueta.Api.Pruebas;

[Collection("api")]
public class ActividadPruebas(ApiFixture api) : IAsyncLifetime
{
    private const string AppAndroid = "Mozilla/5.0 (Linux; Android 16; Pixel 7 Build/BP2A.250605.031; wv) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/141.0.7390.122 Mobile Safari/537.36";
    private const string EdgeWindows = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Safari/537.36 Edg/141.0.0.0";

    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearPersonalAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static object Id() => new { eventoId = Guid.CreateVersion7() };

    private async Task<HttpClient> EntrarDesdeAsync(string usuario, string navegador)
    {
        var cliente = api.Cliente();
        cliente.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", navegador);
        var r = await cliente.PostAsJsonAsync("/api/sesion", new PeticionSesion(usuario, ApiFixture.Contrasena, "es", "prueba"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return cliente;
    }

    private static async Task<CarroDto> Carro(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<CarroDto>(ApiFixture.Json))!;
    }

    [Fact]
    public async Task Cada_accion_aparece_en_la_actividad_con_quien_la_hizo_y_desde_que_aparato()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var desde = api.Reloj.Ahora.AddSeconds(-1);
        var inspector = await EntrarDesdeAsync("mcastro", EdgeWindows);
        var recuperador = await EntrarDesdeAsync("rgomez", AppAndroid);
        var supervisor = await api.EntrarComoAsync("supervision.turno");

        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Id()));
        var c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Guid.CreateVersion7(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "proyección de soldadura" }));
        await Carro(await recuperador.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Id()));
        await Carro(await recuperador.PostAsJsonAsync($"/api/defectos/{c.Defectos.Single().Id}/recuperar", Id()));

        var r = await supervisor.GetAsync($"/api/actividad?desde={Uri.EscapeDataString(desde.ToString("O"))}");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var actividad = (await r.Content.ReadFromJsonAsync<List<ActividadDto>>(ApiFixture.Json))!.Where(a => a.Cabina == cabina).ToList();

        var defecto = Assert.Single(actividad, a => a.Tipo == "defecto");
        Assert.Equal("M. Castro", defecto.Nombre);
        Assert.Equal("Edge · Windows", defecto.Aparato);
        Assert.Equal("proyección de soldadura", defecto.Datos!.Value.GetProperty("problema").GetString());
        Assert.Equal("Soldadura", defecto.Datos!.Value.GetProperty("base").GetString());

        var sello = Assert.Single(actividad, a => a.Tipo == "recuperar");
        Assert.Equal("R. Gómez", sello.Nombre);
        Assert.Equal("app Android", sello.Aparato);
        Assert.False(sello.Diferido);
        Assert.Equal(2, actividad.Count(a => a.Tipo == "lectura"));
    }

    [Theory]
    [InlineData("mcastro")]
    [InlineData("jperez")]
    [InlineData("rgomez")]
    public async Task Solo_supervision_y_administracion_ven_la_actividad(string usuario)
    {
        var persona = await api.EntrarComoAsync(usuario);
        Assert.Equal(HttpStatusCode.Forbidden, (await persona.GetAsync("/api/actividad")).StatusCode);
    }

    [Theory]
    [InlineData(AppAndroid, "app Android")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/141.0.0.0 Mobile Safari/537.36", "Chrome · Android")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SM-S918B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/26.0 Chrome/122.0.0.0 Mobile Safari/537.36", "Samsung Internet · Android")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", "Safari · iPhone")]
    [InlineData(EdgeWindows, "Edge · Windows")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:131.0) Gecko/20100101 Firefox/131.0", "Firefox · Windows")]
    [InlineData("curl/8.9.1", null)]
    [InlineData("", null)]
    public void El_aparato_se_reconoce_por_el_navegador(string navegador, string? esperado) =>
        Assert.Equal(esperado, Aparatos.Describir(navegador));
}
