using System.Net;
using System.Net.Http.Json;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Linea;
using Etiqueta.Api.Tarjetas;
using Etiqueta.Dominio;
using Microsoft.AspNetCore.Mvc;

namespace Etiqueta.Api.Pruebas;

[Collection("api")]
public class CorreccionesQaPruebas(ApiFixture api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearPersonalAsync();
        await api.CrearUsuarioAsync("ipintura.qa", "I. Pintura", "IP", Rol.Inspector, BaseLinea.Pintura);
        await api.CrearUsuarioAsync("rpintura.qa", "R. Pintura", "RP", Rol.Recuperador, BaseLinea.Pintura, "R-P9");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Guid Id() => Guid.CreateVersion7();

    private static async Task<CarroDto> Carro(HttpResponseMessage respuesta)
    {
        if (!respuesta.IsSuccessStatusCode)
            throw new InvalidOperationException($"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<CarroDto>(ApiFixture.Json))!;
    }

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!;

    [Fact]
    public async Task Un_defecto_diferido_deja_sin_efecto_el_VoBo_avisa_y_queda_en_la_cola_de_donde_esta_el_carro()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var soldadura = await api.EntrarComoAsync("mcastro");
        await Carro(await soldadura.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id() }));
        var vobo = await Carro(await soldadura.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Soldadura", new { eventoId = Id(), resultado = "Ok" }));
        Assert.Equal(UbicacionCarro.StockPintura, vobo.Ubicacion);

        var dispositivo = api.Reloj.Ahora.AddMinutes(-5);
        soldadura.DefaultRequestHeaders.Add("X-Diferido", "1");
        var defecto = await soldadura.PostAsJsonAsync($"/api/carros/{cabina}/defectos", new
        {
            eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "punto de soldadura faltante", horaDispositivo = dispositivo
        });
        var carro = await Carro(defecto);

        Assert.Null(carro.VoBos.Single(v => v.Recuadro == Recuadro.Soldadura).Resultado);
        // El pendiente viaja con el carro: lo ve la recuperación de pintura, donde está ahora.
        var pintura = await api.EntrarComoAsync("rpintura.qa");
        var recuperacion = await pintura.GetFromJsonAsync<List<CarroEnColaDto>>("/api/colas/recuperacion?base=Pintura", ApiFixture.Json);
        Assert.Contains(recuperacion!, c => c.Cabina == cabina && c.Problemas.Contains("punto de soldadura faltante"));
        var llamados = await soldadura.GetFromJsonAsync<List<LlamadoDto>>("/api/llamados?base=Soldadura", ApiFixture.Json);
        Assert.Contains(llamados!, l => l.Cabina == cabina && l.Texto.Contains("Vo. Bo."));
    }

    [Fact]
    public async Task Dos_atenciones_simultaneas_dejan_un_solo_ganador_y_el_reenvio_del_ganador_es_idempotente()
    {
        var operario = await api.EntrarComoAsync("jperez");
        var inspector = await api.EntrarComoAsync("mcastro");
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var creado = await operario.PostAsJsonAsync("/api/llamados", new { eventoId = Id(), texto = "necesito apoyo" });
        var llamado = (await creado.Content.ReadFromJsonAsync<LlamadoDto>(ApiFixture.Json))!;
        var eventoInspector = Id();
        var eventoSupervisor = Id();

        var atencionInspector = inspector.PostAsJsonAsync($"/api/llamados/{llamado.Id}/atender", new { eventoId = eventoInspector });
        var atencionSupervisor = supervisor.PostAsJsonAsync($"/api/llamados/{llamado.Id}/atender", new { eventoId = eventoSupervisor });
        var tareas = await Task.WhenAll(atencionInspector, atencionSupervisor);
        var inspectorGano = tareas[0].StatusCode == HttpStatusCode.OK;

        Assert.Single(tareas, r => r.StatusCode == HttpStatusCode.OK);
        var perdedor = Assert.Single(tareas, r => r.StatusCode == HttpStatusCode.Conflict);
        var problema = await Problema(perdedor);
        Assert.Equal("llamado.yaAtendido", problema.Extensions["codigo"]?.ToString());
        var reenvio = inspectorGano
            ? await inspector.PostAsJsonAsync($"/api/llamados/{llamado.Id}/atender", new { eventoId = eventoInspector })
            : await supervisor.PostAsJsonAsync($"/api/llamados/{llamado.Id}/atender", new { eventoId = eventoSupervisor });
        Assert.Equal(HttpStatusCode.OK, reenvio.StatusCode);
    }

    [Fact]
    public async Task El_texto_largo_y_el_problema_fuera_del_catalogo_se_rechazan_con_422()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id() }));

        var largo = await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos", new
        {
            eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = new string('x', 201)
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, largo.StatusCode);
        Assert.Equal("comun.textoLargo", (await Problema(largo)).Extensions["codigo"]?.ToString());

        var inventado = await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos", new
        {
            eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "problema inventado"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inventado.StatusCode);
        Assert.Equal("defecto.problemaNoExiste", (await Problema(inventado)).Extensions["codigo"]?.ToString());

        var control = await inspector.PostAsJsonAsync("/api/llamados", new { eventoId = Id(), texto = "texto\u0001invalido" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, control.StatusCode);
        Assert.Equal("comun.textoInvalido", (await Problema(control)).Extensions["codigo"]?.ToString());
    }

    [Fact]
    public async Task Cinco_envios_simultaneos_del_mismo_defecto_son_idempotentes()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id() }));
        var cuerpo = new { eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "punto de soldadura faltante" };

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos", cuerpo)));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var carro = await Carro(await inspector.GetAsync($"/api/carros/{cabina}"));
        Assert.Single(carro.Defectos);
    }

    [Fact]
    public async Task Dos_tarjetas_distintas_asignadas_al_mismo_carro_devuelven_un_conflicto_y_nunca_un_500()
    {
        var (cabina, _) = await api.CrearCarroAsync(conTarjeta: false);
        var (_, primera) = await api.CrearCarroAsync(conTarjeta: false);
        var (_, segunda) = await api.CrearCarroAsync(conTarjeta: false);
        var preparador = await api.EntrarComoAsync("atorres");

        var respuestas = await Task.WhenAll(
            preparador.PostAsJsonAsync($"/api/tarjetas/{primera}/asignar", new { eventoId = Id(), cabina }),
            preparador.PostAsJsonAsync($"/api/tarjetas/{segunda}/asignar", new { eventoId = Id(), cabina }));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task La_tarjeta_asignada_informa_la_cabina_y_la_base_actual()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id() }));

        var leida = await inspector.GetFromJsonAsync<TarjetaDto>($"/api/tarjetas/{tarjeta}", ApiFixture.Json);

        Assert.Equal(cabina, leida!.Cabina);
        Assert.Equal(BaseLinea.Soldadura, leida.BaseActual);
    }
}
