using System.Net;
using System.Net.Http.Json;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;

namespace Etiqueta.Api.Pruebas;

[Collection("api")]
public class SesionPruebas(ApiFixture api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearUsuarioAsync("mcastro", "M. Castro", "MC", Rol.Inspector, BaseLinea.Soldadura);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static PeticionSesion Peticion(string contrasena = ApiFixture.Contrasena) => new("mcastro", contrasena, "es", "prueba");

    [Fact]
    public async Task El_turno_se_detecta_con_la_hora_del_servidor()
    {
        var turno = await api.Cliente().GetFromJsonAsync<TurnoDto>("/api/turno");

        Assert.Equal("B", turno!.Id);
    }

    [Fact]
    public async Task Al_entrar_a_las_18_55_la_sesion_vence_a_las_22_50()
    {
        var respuesta = await api.Cliente().PostAsJsonAsync("/api/sesion", Peticion());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var sesion = await respuesta.Content.ReadFromJsonAsync<SesionDto>();
        Assert.Equal("B", sesion!.Turno.Id);
        Assert.Equal(new DateTimeOffset(2026, 10, 20, 22, 50, 0, TimeSpan.FromHours(-5)), sesion.Vence);
        Assert.Equal("MC", sesion.Iniciales);
        Assert.Equal("Inspector", sesion.Rol);
    }

    // «Mantener la cuenta activa»: la cookie lleva fecha de vencimiento (fin del turno) y sobrevive a cerrar
    // el navegador o la app. Sin marcarla, es de sesión. Una app vieja que no envía la opción se mantiene, como antes.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, true)]
    public async Task Mantener_la_cuenta_activa_hace_que_la_cookie_dure_hasta_el_fin_del_turno(bool? mantener, bool conVencimiento)
    {
        using var cliente = api.CreateDefaultClient(new Uri("http://localhost"));
        cliente.DefaultRequestHeaders.Add("X-Etiqueta", "1");

        var r = await cliente.PostAsJsonAsync("/api/sesion", new { usuario = "mcastro", contrasena = ApiFixture.Contrasena, idioma = "es", dispositivo = "prueba", mantener });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var cookie = r.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("etiqueta.sesion="));
        Assert.Equal(conVencimiento, cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Con_la_contrasena_equivocada_no_entra()
    {
        var respuesta = await api.Cliente().PostAsJsonAsync("/api/sesion", Peticion("otra-cosa-999"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_sesion_no_hay_acceso()
    {
        var respuesta = await api.Cliente().GetAsync("/api/sesion");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task La_sesion_sirve_durante_el_turno_y_deja_de_servir_al_terminar()
    {
        var cliente = api.Cliente();
        api.PonerHora(13, 0);
        (await cliente.PostAsJsonAsync("/api/sesion", Peticion())).EnsureSuccessStatusCode();

        api.PonerHora(13, 54);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/sesion")).StatusCode);

        api.PonerHora(13, 55);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/sesion")).StatusCode);
    }

    [Fact]
    public async Task Una_peticion_que_modifica_datos_sin_la_cabecera_propia_se_rechaza()
    {
        var cliente = api.CreateClient();

        var respuesta = await cliente.PostAsJsonAsync("/api/sesion", Peticion());

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }
}

[CollectionDefinition("api")]
public class ColeccionApi : ICollectionFixture<ApiFixture>;
