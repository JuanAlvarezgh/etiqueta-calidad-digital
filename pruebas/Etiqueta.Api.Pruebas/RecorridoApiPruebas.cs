using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Garantia;
using Etiqueta.Api.Linea;
using Etiqueta.Api.Tarjetas;
using Etiqueta.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Etiqueta.Infraestructura;

namespace Etiqueta.Api.Pruebas;

// El recorrido de la demo, por HTTP y contra PostgreSQL real: cada persona con su propia sesión.
[Collection("api")]
public class RecorridoApiPruebas(ApiFixture api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearPersonalAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Guid Id() => Guid.CreateVersion7();

    private static async Task<CarroDto> Carro(HttpResponseMessage r)
    {
        if (!r.IsSuccessStatusCode) Assert.Fail($"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<CarroDto>(ApiFixture.Json))!;
    }

    private static async Task<string> Problema(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())!.Detail ?? "";

    private static object Lectura() => new { eventoId = Id() };

    [Fact]
    public async Task Recorrido_de_soldadura_de_punta_a_punta()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        var operario = await api.EntrarComoAsync("jperez");
        var recuperador = await api.EntrarComoAsync("rgomez");

        // El inspector escanea: el carro entra a Soldadura.
        var c = await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        Assert.Equal(UbicacionCarro.Soldadura, c.Ubicacion);

        // El operario reporta sin escribir: pieza, celda y problema de la lista.
        c = await Carro(await operario.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "ldder".Replace("dd", "d").ToUpper(), celda = "2b", problema = "proyección de soldadura" }));
        var reporte = Assert.Single(c.Defectos);
        Assert.Equal(EstadoDefecto.Reportado, reporte.Estado);
        Assert.Equal("2B", reporte.Celda);

        // El inspector confirma y registra otro.
        c = await Carro(await inspector.PostAsJsonAsync($"/api/defectos/{reporte.Id}/confirmar", new { eventoId = Id() }));
        c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "PDD", celda = "4B", problema = "pestaña deformada" }));
        Assert.All(c.Defectos, d => Assert.Equal(EstadoDefecto.Pendiente, d.Estado));
        Assert.False(c.VoBos.Single(v => v.Recuadro == Recuadro.Soldadura).Habilitado);

        // El recuperador escanea y sella los dos.
        await Carro(await recuperador.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        foreach (var d in c.Defectos)
            c = await Carro(await recuperador.PostAsJsonAsync($"/api/defectos/{d.Id}/recuperar", new { eventoId = Id() }));
        Assert.All(c.Defectos, d => Assert.Equal("R-S1", d.SelloRecuperacion));

        // El inspector valida con su sello cuadrado y da el Vo. Bo.: el carro va al stock de pintura.
        foreach (var d in c.Defectos)
            c = await Carro(await inspector.PostAsJsonAsync($"/api/defectos/{d.Id}/validar", new { eventoId = Id() }));
        Assert.All(c.Defectos, d => Assert.Equal("OK MC", d.SelloValidacion));
        c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Soldadura", new { eventoId = Id(), resultado = "Ok" }));

        Assert.Equal(UbicacionCarro.StockPintura, c.Ubicacion);
        Assert.Equal("M. Castro", c.VoBos.Single(v => v.Recuadro == Recuadro.Soldadura).Usuario);
        var eventos = await api.EnLaBaseAsync(db => db.Eventos.CountAsync(e => e.Cabina == cabina));
        Assert.Equal(10, eventos);
    }

    [Fact]
    public async Task Un_eventoId_repetido_no_duplica_el_defecto()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        var cuerpo = new { eventoId = Id(), @base = "Soldadura", pieza = "TRA", celda = "1A", problema = "deformación de chapa" };

        var primero = await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos", cuerpo);
        var segundo = await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos", cuerpo);

        Assert.Single((await Carro(primero)).Defectos);
        Assert.True(segundo.Headers.Contains("X-Duplicado"));
        Assert.Single((await Carro(segundo)).Defectos);
    }

    [Fact]
    public async Task Sin_escanear_el_recuperador_no_puede_sellar()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        var c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "SUP", celda = "2C", problema = "proyección de soldadura" }));

        var recuperador = await api.EntrarComoAsync("rgomez");
        var r = await recuperador.PostAsJsonAsync($"/api/defectos/{c.Defectos[0].Id}/recuperar", new { eventoId = Id() });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Contains("Escanee", await Problema(r));
    }

    [Fact]
    public async Task Una_tarjeta_libre_al_escanearse_pide_devolverla_a_base_rodante()
    {
        var (_, tarjeta) = await api.CrearCarroAsync(conTarjeta: false);
        var inspector = await api.EntrarComoAsync("mcastro");

        var r = await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal($"La tarjeta {tarjeta} no tiene carro. Devuélvala a base rodante.", await Problema(r));
    }

    [Fact]
    public async Task En_base_rodante_la_tarjeta_libre_toma_el_siguiente_carro_y_no_se_reasigna()
    {
        var (_, tarjeta) = await api.CrearCarroAsync(conTarjeta: false);
        var preparador = await api.EntrarComoAsync("atorres");
        // Sin secuencial cargado para hoy, base rodante toma los carros sueltos (sin fecha programada).
        var siguiente = await api.EnLaBaseAsync(db => db.Carros
            .Where(c => c.FechaProgramada == null && c.TarjetaActual == null && c.Ubicacion == UbicacionCarro.BaseRodante)
            .OrderBy(c => c.Secuencia).Select(c => c.Cabina).FirstAsync());

        var r = await preparador.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/asignar", new { eventoId = Id() });
        r.EnsureSuccessStatusCode();
        var asignacion = await r.Content.ReadFromJsonAsync<AsignacionDto>(ApiFixture.Json);
        Assert.Equal(siguiente, asignacion!.Cabina);
        var cabina = asignacion.Cabina;

        var otra = await preparador.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/asignar", new { eventoId = Id() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, otra.StatusCode);
        Assert.Contains(cabina, await Problema(otra));
    }

    [Fact]
    public async Task El_dibujo_de_piezas_solo_se_entrega_con_sesion()
    {
        var sinSesion = await api.Cliente().GetAsync("/api/recursos/dibujo-piezas");
        var conSesion = await (await api.EntrarComoAsync("jperez")).GetAsync("/api/recursos/dibujo-piezas");

        Assert.Equal(HttpStatusCode.Unauthorized, sinSesion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, conSesion.StatusCode);
        Assert.Equal("image/jpeg", conSesion.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task El_operario_no_puede_dar_un_VoBo()
    {
        var (cabina, _) = await api.CrearCarroAsync();
        var operario = await api.EntrarComoAsync("jperez");

        var r = await operario.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Soldadura", new { eventoId = Id(), resultado = "Ok" });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task El_reporte_del_operario_le_llega_al_inspector_como_llamado()
    {
        var (cabina, _) = await api.CrearCarroAsync();
        var operario = await api.EntrarComoAsync("jperez");
        await Carro(await operario.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "LIZO", celda = "1H", problema = "punto de soldadura faltante" }));

        var inspector = await api.EntrarComoAsync("mcastro");
        var llamados = await inspector.GetFromJsonAsync<List<LlamadoDto>>("/api/llamados", ApiFixture.Json);

        Assert.Contains(llamados!, l => l.Cabina == cabina && l.Texto.Contains("LIZO 1H"));
    }

    [Fact]
    public async Task Si_dos_personas_cambian_el_mismo_carro_a_la_vez_la_segunda_recibe_conflicto()
    {
        var (cabina, _) = await api.CrearCarroAsync();
        var inspector = new Usuario(Guid.NewGuid(), "M. Castro", "MC", Rol.Inspector, BaseLinea.Soldadura, null);
        using var a1 = api.Services.CreateScope();
        using var a2 = api.Services.CreateScope();
        var db1 = a1.ServiceProvider.GetRequiredService<ContextoEtiqueta>();
        var db2 = a2.ServiceProvider.GetRequiredService<ContextoEtiqueta>();
        var c1 = (await db1.CarroCompletoAsync(cabina))!;
        var c2 = (await db2.CarroCompletoAsync(cabina))!;

        c1.Escanear(inspector, api.Reloj.Ahora);
        c1.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Ubicacion.EnPieza("TOR", "1A"), "deformación de chapa", inspector, api.Reloj.Ahora);
        c2.Escanear(inspector, api.Reloj.Ahora);
        c2.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Soldadura, Ubicacion.EnPieza("CAP", "1A"), "deformación de chapa", inspector, api.Reloj.Ahora);
        await db1.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());
    }

    [Fact]
    public async Task Una_tarjeta_no_puede_quedar_activa_en_dos_carros()
    {
        var (_, tarjeta) = await api.CrearCarroAsync();
        var (otra, _) = await api.CrearCarroAsync(conTarjeta: false);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => api.EnLaBaseAsync(async db =>
        {
            var c = (await db.CarroCompletoAsync(otra))!;
            c.AsignarTarjeta(tarjeta, new Usuario(Guid.NewGuid(), "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, null), api.Reloj.Ahora);
            return await db.SaveChangesAsync();
        }));
        Assert.Contains("ix_carros_tarjeta_actual", error.InnerException!.Message);
    }

    [Fact]
    public async Task El_pagador_certifica_con_su_contrasena_y_la_tarjeta_vuelve_al_buzon()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync(preparar: c => LlevarHastaVoBoMadc(c, api.Reloj.Ahora));
        var pagador = await api.EntrarComoAsync("svelez");
        var chequeo = Reglas.ChequeoAntesDeEntregar.ToArray();

        var mala = await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar", new { eventoId = Id(), contrasena = "no-es-la-mia", chequeo });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mala.StatusCode);

        var r = await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar", new { eventoId = Id(), contrasena = ApiFixture.Contrasena, chequeo });
        r.EnsureSuccessStatusCode();
        var certificado = await r.Content.ReadFromJsonAsync<CertificadoDto>(ApiFixture.Json);

        Assert.Equal(tarjeta, certificado!.TarjetaLiberada);
        Assert.Equal(UbicacionCarro.Certificado, certificado.Carro.Ubicacion);
        Assert.Equal("S. Vélez", certificado.Carro.Certificacion!.Nombre);
        var estado = await api.EnLaBaseAsync(db => db.Tarjetas.Where(t => t.Numero == tarjeta).Select(t => t.Estado).SingleAsync());
        Assert.Equal(EstadoTarjeta.Libre, estado);
        var datos = await api.EnLaBaseAsync(db => db.Eventos.Where(e => e.Cabina == cabina && e.Tipo == "certificacion").Select(e => e.Datos).SingleAsync());
        Assert.DoesNotContain("contrasena", datos);
    }

    [Fact]
    public async Task De_los_controles_a_MADC_un_NOK_se_recupera_en_la_ficha_y_el_carro_queda_listo()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync(preparar: c => LlevarHastaControles(c, api.Reloj.Ahora));
        var control = await api.EntrarComoAsync("dmesa");
        await Carro(await control.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        CarroDto c = null!;
        foreach (var r in new[] { "Pev", "Alineacion", "Rodaje", "Pista", "Guaje", "Pesd", "Vigilancia" })
            c = await Carro(await control.PostAsJsonAsync($"/api/carros/{cabina}/vobo/{r}", r == "Guaje"
                ? (object)new { eventoId = Id(), resultado = "Nok", detalle = "fuga de líquido" }
                : new { eventoId = Id(), resultado = "Ok" }));
        Assert.Equal(UbicacionCarro.Madc, c.Ubicacion);
        var pendiente = Assert.Single(c.Defectos);
        Assert.Equal("motor y caja", pendiente.Sistema);

        var recuperador = await api.EntrarComoAsync("lrios");
        c = await Carro(await recuperador.PostAsJsonAsync($"/api/carros/{cabina}/ficha", new
        {
            eventoId = Id(), sistema = "motor y caja",
            chequeo = new { retoqueHecho = true, controlRealizado = true, sinDanosAlrededor = true },
            piezasIntervenidas = new[] { "racor" },
        }));
        Assert.Equal("R-M", c.Defectos[0].SelloRecuperacion);

        var inspector = await api.EntrarComoAsync("parango");
        await Carro(await inspector.PostAsJsonAsync($"/api/defectos/{pendiente.Id}/validar", new { eventoId = Id() }));
        await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Madc", new { eventoId = Id(), resultado = "Ok" }));

        var pagador = await api.EntrarComoAsync("svelez");
        var lista = await pagador.GetFromJsonAsync<List<CarroResumenDto>>("/api/carros?ubicacion=Madc", ApiFixture.Json);
        Assert.True(lista!.Single(x => x.Cabina == cabina).Listo);
    }

    private static Carro LlevarHastaControles(Carro c, DateTimeOffset hora)
    {
        Usuario U(Rol rol, BaseLinea b, string ini) => new(Guid.NewGuid(), ini, ini, rol, b, null);
        c.Escanear(U(Rol.Inspector, BaseLinea.Soldadura, "MC"), hora);
        c.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Soldadura, "MC"), hora);
        c.ConfirmarChasis(U(Rol.Inspector, BaseLinea.Pintura, "ET"), true, hora);
        c.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Pintura, "ET"), hora);
        var control = U(Rol.ControlFinal, BaseLinea.ControlesFinales, "DM");
        c.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-1", control, hora);
        c.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A", control, hora);
        c.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Ensamble, "LM"), hora);
        return c;
    }

    [Fact]
    public async Task El_tablero_responde_al_supervisor_aunque_no_haya_historia_y_no_a_la_linea()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        foreach (var ruta in new[] { "/api/tablero/conteos", "/api/tablero/trazabilidad", "/api/tablero/prediccion?comparar=semana", "/api/tablero/conteos?turno=anterior" })
            Assert.Equal(HttpStatusCode.OK, (await supervisor.GetAsync(ruta)).StatusCode);

        var operario = await api.EntrarComoAsync("jperez");
        Assert.Equal(HttpStatusCode.Forbidden, (await operario.GetAsync("/api/tablero/conteos")).StatusCode);
    }

    [Fact]
    public async Task Garantia_encuentra_el_carro_por_vin_cabina_u_orden_y_la_hoja_certificada_esta_integra()
    {
        var (cabina, _) = await api.CrearCarroAsync(preparar: c => LlevarHastaVoBoMadc(c, api.Reloj.Ahora));
        var pagador = await api.EntrarComoAsync("svelez");
        (await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
            new { eventoId = Id(), contrasena = ApiFixture.Contrasena, chequeo = Reglas.ChequeoAntesDeEntregar.ToArray() })).EnsureSuccessStatusCode();
        var garantia = await api.EntrarComoAsync("cmejia");
        var (vin, orden) = await api.EnLaBaseAsync(db => db.Carros.Where(c => c.Cabina == cabina).Select(c => new { c.Vin, c.OrdenFabricacion }).SingleAsync())
            is var x ? (x.Vin, x.OrdenFabricacion) : default;

        foreach (var q in new[] { cabina, vin, vin[^6..], orden })
        {
            var r = await garantia.GetFromJsonAsync<List<ResultadoBusquedaDto>>($"/api/garantia/buscar?q={q}", ApiFixture.Json);
            Assert.Contains(r!, c => c.Cabina == cabina);
        }
        var g = await garantia.GetFromJsonAsync<GarantiaDto>($"/api/garantia/{cabina}", ApiFixture.Json);
        Assert.Equal("integro", g!.Integridad.Estado);
        Assert.Matches("^[0-9a-f]{64}$", g.Integridad.Huella);
    }

    [Fact]
    public async Task La_huella_sobrevive_la_precision_de_PostgreSQL_con_horas_reales()
    {
        // El reloj real tiene décimas de microsegundo; PostgreSQL guarda microsegundos. Una hora que termina
        // en ,9999999 s distingue truncar de redondear: si no coincidieran, toda hoja saldría «alterada».
        api.Reloj.Ahora = api.Reloj.Ahora.AddTicks(9_999_999);
        var (cabina, _) = await api.CrearCarroAsync(preparar: c => LlevarHastaVoBoMadc(c, api.Reloj.Ahora));
        api.Reloj.Ahora = api.Reloj.Ahora.AddTicks(4_567_893); // la firma queda en ,4567892 s: el séptimo dígito no es cero
        var pagador = await api.EntrarComoAsync("svelez");
        (await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
            new { eventoId = Id(), contrasena = ApiFixture.Contrasena, chequeo = Reglas.ChequeoAntesDeEntregar.ToArray() })).EnsureSuccessStatusCode();

        var garantia = await api.EntrarComoAsync("cmejia");
        var v = await garantia.GetFromJsonAsync<IntegridadDto>($"/api/garantia/{cabina}/verificar", ApiFixture.Json);
        Assert.Equal("integro", v!.Estado);
    }

    [Fact]
    public async Task Si_alguien_cambia_la_hoja_en_la_base_despues_de_la_firma_garantia_lo_detecta()
    {
        var (cabina, _) = await api.CrearCarroAsync(preparar: c => LlevarHastaVoBoMadc(c, api.Reloj.Ahora));
        var pagador = await api.EntrarComoAsync("svelez");
        (await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
            new { eventoId = Id(), contrasena = ApiFixture.Contrasena, chequeo = Reglas.ChequeoAntesDeEntregar.ToArray() })).EnsureSuccessStatusCode();

        await api.EnLaBaseAsync(db => db.Database.ExecuteSqlAsync($"update vobos set datos = 'M-99999' where cabina = {cabina} and recuadro = 'Motor'"));

        var garantia = await api.EntrarComoAsync("cmejia");
        var v = await garantia.GetFromJsonAsync<IntegridadDto>($"/api/garantia/{cabina}/verificar", ApiFixture.Json);
        Assert.Equal("alterado", v!.Estado);
    }

    private static HttpRequestMessage Diferida(string ruta, object cuerpo)
    {
        var m = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = JsonContent.Create(cuerpo) };
        m.Headers.Add("X-Diferido", "1");
        return m;
    }

    [Fact]
    public async Task Lo_que_llega_tarde_de_la_cola_conserva_la_hora_en_que_paso()
    {
        api.PonerHora(18, 40);
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));
        var c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "PDI", celda = "3C", problema = "pestaña deformada" }));

        // Sin red: el recuperador escaneó a las 18:47 y selló a las 18:49; la cola llega a las 18:55.
        api.PonerHora(18, 55);
        var recuperador = await api.EntrarComoAsync("rgomez");
        var escaneo = api.Reloj.Ahora.AddMinutes(-8);
        var sello = api.Reloj.Ahora.AddMinutes(-6);
        (await recuperador.SendAsync(Diferida($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id(), horaDispositivo = escaneo }))).EnsureSuccessStatusCode();
        var eventoSello = Id();
        c = await Carro(await recuperador.SendAsync(Diferida($"/api/defectos/{c.Defectos[0].Id}/recuperar", new { eventoId = eventoSello, horaDispositivo = sello })));

        Assert.Equal(sello, c.Defectos[0].Historial.Single(m => m.Accion == AccionDefecto.Recuperado).Hora);
        var evento = await api.EnLaBaseAsync(db => db.Eventos.SingleAsync(e => e.Id == eventoSello));
        Assert.True(evento.Diferido);
        Assert.Equal(360, evento.DesfaseSegundos);
    }

    [Fact]
    public async Task Un_escaneo_sin_red_no_cae_en_el_carro_que_tiene_la_tarjeta_ahora()
    {
        api.PonerHora(18, 40);
        var (cabinaVieja, tarjeta) = await api.CrearCarroAsync();
        var escaneo = api.Reloj.Ahora;
        var eventoAplicado = Id();
        var recuperador = await api.EntrarComoAsync("rgomez");
        (await recuperador.SendAsync(Diferida($"/api/tarjetas/{tarjeta}/lectura",
            new { eventoId = eventoAplicado, horaDispositivo = escaneo, cabina = cabinaVieja }))).EnsureSuccessStatusCode();

        // Mientras otro celular estaba sin red, la tarjeta se liberó y quedó en un carro nuevo.
        var (cabinaNueva, _) = await api.CrearCarroAsync(conTarjeta: false);
        await api.EnLaBaseAsync(async db =>
        {
            // El carro viejo se certificó y entregó la tarjeta (aquí se abrevia en la base).
            await db.Database.ExecuteSqlAsync($"update carros set tarjeta_actual = null where cabina = {cabinaVieja}");
            var t = await db.Tarjetas.SingleAsync(x => x.Numero == tarjeta);
            var otro = await db.Carros.SingleAsync(c => c.Cabina == cabinaNueva);
            t.Liberar(api.Reloj.Ahora);
            t.Asignar(cabinaNueva, api.Reloj.Ahora);
            otro.AsignarTarjeta(tarjeta, new Usuario(Guid.NewGuid(), "A. Torres", "AT", Rol.Preparador, BaseLinea.Soldadura, "base rodante"), api.Reloj.Ahora);
            return await db.SaveChangesAsync();
        });

        api.PonerHora(18, 55);
        var tarde = await recuperador.SendAsync(Diferida($"/api/tarjetas/{tarjeta}/lectura",
            new { eventoId = Id(), horaDispositivo = escaneo.AddMinutes(5), cabina = cabinaVieja }));
        Assert.Equal(422, (int)tarde.StatusCode);
        // El error trae código y datos para que cada celular lo muestre en su idioma.
        var problema = await tarde.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("tarjeta.otroCarro", problema.GetProperty("codigo").GetString());
        Assert.Equal(cabinaNueva, problema.GetProperty("datos").GetProperty("cabina").GetString());
        Assert.Contains(cabinaNueva, problema.GetProperty("detail").GetString());

        // El reenvío de lo que ya se aplicó sigue contestando igual, con el carro de entonces.
        var repetido = await Carro(await recuperador.SendAsync(Diferida($"/api/tarjetas/{tarjeta}/lectura",
            new { eventoId = eventoAplicado, horaDispositivo = escaneo, cabina = cabinaVieja })));
        Assert.Equal(cabinaVieja, repetido.Cabina);

        // En línea manda el estado de ahora, aunque el celular recuerde el carro viejo.
        var enLinea = await Carro(await recuperador.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura",
            new { eventoId = Id(), cabina = cabinaVieja }));
        Assert.Equal(cabinaNueva, enLinea.Cabina);
    }

    [Fact]
    public async Task Una_hora_de_dispositivo_increible_no_se_acepta_y_manda_el_servidor()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var inspector = await api.EntrarComoAsync("mcastro");
        await Carro(await inspector.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", Lectura()));

        // Un reloj de hace dos días, y una petición en línea con hora propia: en ambos casos manda el servidor.
        var c = await Carro(await inspector.SendAsync(Diferida($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "TOR", celda = "1A", problema = "deformación de chapa", horaDispositivo = api.Reloj.Ahora.AddDays(-2) })));
        Assert.Equal(api.Reloj.Ahora, c.Defectos.Single().CreadoEn);

        c = await Carro(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "CAP", celda = "1A", problema = "deformación de chapa", horaDispositivo = api.Reloj.Ahora.AddMinutes(-3) }));
        Assert.All(c.Defectos, d => Assert.Equal(api.Reloj.Ahora, d.CreadoEn));
    }

    // Lleva el carro por toda la línea con el dominio, para probar solo la certificación por HTTP.
    internal static Carro LlevarHastaVoBoMadc(Carro c, DateTimeOffset hora)
    {
        Usuario U(Rol rol, BaseLinea b, string ini) => new(Guid.NewGuid(), ini, ini, rol, b, null);
        c.Escanear(U(Rol.Inspector, BaseLinea.Soldadura, "MC"), hora);
        c.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Soldadura, "MC"), hora);
        c.ConfirmarChasis(U(Rol.Inspector, BaseLinea.Pintura, "ET"), true, hora);
        c.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Pintura, "ET"), hora);
        var control = U(Rol.ControlFinal, BaseLinea.ControlesFinales, "DM");
        c.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-1", control, hora);
        c.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A", control, hora);
        c.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Ensamble, "LM"), hora);
        foreach (var r in Recuadros.ControlesFinales) c.DarVoBo(r, Resultado.Ok, null, null, control, hora);
        c.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Madc, "PA"), hora);
        return c;
    }
}
