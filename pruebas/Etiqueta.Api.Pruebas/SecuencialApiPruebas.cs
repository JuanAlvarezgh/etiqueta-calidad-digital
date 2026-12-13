using System.Net;
using System.Net.Http.Json;
using Etiqueta.Api.Carros;
using Etiqueta.Api.Garantia;
using Etiqueta.Api.Secuencial;
using Etiqueta.Api.Tablero;
using Etiqueta.Api.Tarjetas;
using Etiqueta.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Pruebas;

// Secuencial con fecha, base rodante (automático y manual), descripción del defecto,
// predicción por lote y resumen del turno. Por HTTP, cada persona con su sesión, contra PostgreSQL real.
// Cada prueba usa su propia fecha, y la colección tiene su propia base: la simulación del turno completo deja
// miles de eventos y no debe tapar los de las demás pruebas.
[CollectionDefinition("secuencial")]
public class ColeccionSecuencial : ICollectionFixture<ApiFixture>;

[Collection("secuencial")]
public class SecuencialApiPruebas(ApiFixture api) : IAsyncLifetime
{
    private static readonly TimeSpan Bogota = TimeSpan.FromHours(-5);

    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearPersonalAsync();
        await api.CrearUsuarioAsync("etorres", "E. Torres", "ET", Rol.Inspector, BaseLinea.Pintura);
        await api.CrearUsuarioAsync("cguiza", "C. Güiza", "CG", Rol.Recuperador, BaseLinea.Pintura, "R-P1");
        await api.CrearUsuarioAsync("lmunoz", "L. Muñoz", "LM", Rol.Inspector, BaseLinea.Ensamble);
        await api.CrearUsuarioAsync("apena", "A. Peña", "AP", Rol.Recuperador, BaseLinea.Ensamble, "R-E3");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Guid Id() => Guid.CreateVersion7();

    private void Hora(int dia, int mes, int hora, int minuto, int segundo = 0) =>
        api.Reloj.Ahora = new DateTimeOffset(2026, mes, dia, hora, minuto, segundo, Bogota);

    private static async Task<T> Leer<T>(HttpResponseMessage r)
    {
        if (!r.IsSuccessStatusCode) Assert.Fail($"{(int)r.StatusCode} {r.RequestMessage?.RequestUri}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;
    }

    private static async Task<(int Estado, string Codigo, string Texto, Dictionary<string, string> Datos)> Error(HttpResponseMessage r)
    {
        var p = (await r.Content.ReadFromJsonAsync<ProblemDetails>())!;
        var datos = p.Extensions.TryGetValue("datos", out var d) && d is System.Text.Json.JsonElement e
            ? e.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString() ?? "")
            : [];
        return ((int)r.StatusCode, p.Extensions["codigo"]?.ToString() ?? "", p.Detail ?? "", datos);
    }

    private async Task CrearTarjetasAsync(IEnumerable<string> numeros)
    {
        var lista = numeros.ToList();
        await api.EnLaBaseAsync(async db =>
        {
            var existentes = await db.Tarjetas.Where(t => lista.Contains(t.Numero)).Select(t => t.Numero).ToListAsync();
            db.Tarjetas.AddRange(lista.Except(existentes).Select(n => new Tarjeta(n, null)));
            return await db.SaveChangesAsync();
        });
    }

    private static Task<HttpResponseMessage> Cargar(HttpClient quien, DateOnly fecha, string turno, object[] filas) =>
        quien.PostAsJsonAsync("/api/secuencial", new { eventoId = Id(), fecha, turno, filas });

    private static object Fila(string prefijo, string lote, string destino, string version, int cantidad = 4, string? modelo = null) =>
        new { prefijo, lote, destino, version, cantidad, modelo };

    private static Task<HttpResponseMessage> Asignar(HttpClient quien, string tarjeta, DateOnly fecha, string? cabina = null) =>
        quien.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/asignar", new { eventoId = Id(), fecha, cabina });

    private static Task<HttpResponseMessage> Leer(HttpClient quien, string tarjeta) =>
        quien.PostAsJsonAsync($"/api/tarjetas/{tarjeta}/lectura", new { eventoId = Id() });

    private static Task<HttpResponseMessage> VoBo(HttpClient quien, string cabina, string recuadro, string resultado = "Ok", string? detalle = null) =>
        quien.PostAsJsonAsync($"/api/carros/{cabina}/vobo/{recuadro}", new { eventoId = Id(), resultado, detalle });

    // ---------------------------------------------------------------- Carga del secuencial

    [Fact]
    public async Task El_secuencial_de_la_foto_se_carga_completo_en_lotes_y_con_el_modelo_de_cada_version()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var fecha = new DateOnly(2026, 11, 2);

        var carga = await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "TA", SecuencialDeLaFoto.Cuerpo()));

        Assert.Equal((46, 181), (carga.Lotes, carga.Carros));
        var lotes = await supervisor.GetFromJsonAsync<List<LoteResumenDto>>($"/api/secuencial?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);
        Assert.Equal(SecuencialDeLaFoto.Filas.Select(f => $"{f.Prefijo} {f.Lote}"), lotes!.Select(l => $"{l.Prefijo} {l.Lote}"));
        Assert.All(lotes!, l => Assert.Equal("A", l.Turno));
        Assert.Equal("Duster", lotes.Single(l => l.Lote == "720").Modelo);
        Assert.Equal("Logan", lotes.Single(l => l.Lote == "2476").Modelo);
        Assert.Equal("Kwid", lotes.Single(l => l.Prefijo == "AOM" && l.Lote == "246").Modelo);
        Assert.Equal(1, lotes.Single(l => l.Lote == "1439").Cantidad);

        var dia = await supervisor.GetFromJsonAsync<SecuenciaDto>($"/api/secuencia/turno?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);
        Assert.True(dia!.HaySecuencial);
        Assert.Equal((181, 0), (dia.Total, dia.Asignados));
        // Cada carro sabe su lote y su posición: los 4 del lote ABD 720 van del 1 al 4.
        Assert.Equal([1, 2, 3, 4], dia.Carros.Where(c => c.Lote!.Numero == "720").Select(c => c.Lote!.Posicion));
        Assert.All(dia.Carros, c => Assert.Equal(EstadoEnSecuencial.Pendiente, c.Estado));
    }

    [Fact]
    public async Task Una_fila_mal_escrita_o_un_lote_repetido_no_carga_nada_y_dice_en_que_fila_esta()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var fecha = new DateOnly(2026, 11, 5);
        int Carros() => api.EnLaBaseAsync(db => db.Carros.CountAsync(c => c.FechaProgramada == fecha)).Result;

        var mal = await Error(await Cargar(supervisor, fecha, "A", [Fila("ABB", "1", "COL", "4X4"), Fila("ABB", "2", "C", "4X4")]));
        Assert.Equal((422, "secuencial.destino", "2"), (mal.Estado, mal.Codigo, mal.Datos["fila"]));
        Assert.StartsWith("Fila 2:", mal.Texto);

        var dos = await Error(await Cargar(supervisor, fecha, "A", [Fila("ABB", "1", "COL", "4X4"), Fila("abb", " 1", "COL", "4X4")]));
        Assert.Equal("secuencial.loteRepetido", dos.Codigo);

        var raro = await Error(await Cargar(supervisor, fecha, "A", [Fila("XYZ", "1", "COL", "ARKANA")]));
        Assert.Equal("secuencial.modelo", raro.Codigo);
        Assert.Equal(0, Carros());

        // Con el modelo escrito a mano, la versión desconocida sí entra.
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "B", [Fila("XYZ", "1", "COL", "ARKANA", 2, "duster")]));
        var ya = await Error(await Cargar(supervisor, fecha, "B", [Fila("XYZ", "1", "COL", "ARKANA", 2, "Duster")]));
        Assert.Equal("secuencial.loteYaCargado", ya.Codigo);
        Assert.Equal(2, Carros());
    }

    [Fact]
    public async Task Un_lote_sin_carros_en_la_linea_se_puede_borrar_y_uno_en_uso_no()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var fecha = new DateOnly(2026, 11, 6);
        await CrearTarjetasAsync(["T-5101"]);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("ABB", "11", "COL", "4X4"), Fila("IB", "12", "COL", "LOGAN")]));
        await Leer<AsignacionDto>(await Asignar(preparador, "T-5101", fecha));

        var enUso = await Error(await supervisor.PostAsJsonAsync("/api/secuencial/borrar", new { eventoId = Id(), fecha, prefijo = "ABB", lote = "11" }));
        Assert.Equal("secuencial.loteEnUso", enUso.Codigo);

        (await supervisor.PostAsJsonAsync("/api/secuencial/borrar", new { eventoId = Id(), fecha, prefijo = "ib", lote = "12" })).EnsureSuccessStatusCode();
        Assert.Equal(4, await api.EnLaBaseAsync(db => db.Carros.CountAsync(c => c.FechaProgramada == fecha)));
    }

    [Fact]
    public async Task El_operario_no_carga_el_secuencial()
    {
        var operario = await api.EntrarComoAsync("jperez");

        var r = await Cargar(operario, new DateOnly(2026, 11, 7), "A", [Fila("ABB", "1", "COL", "4X4")]);

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    // ---------------------------------------------------------------- Base rodante

    [Fact]
    public async Task Las_tarjetas_toman_los_carros_en_el_orden_del_secuencial_de_su_fecha()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var fecha = new DateOnly(2026, 11, 9);
        var tarjetas = Enumerable.Range(5201, 6).Select(n => $"T-{n}").ToList();
        await CrearTarjetasAsync(tarjetas);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("AOM", "301", "MEX", "KWID MY26 6A"), Fila("ABD", "302", "COL", "HR13 CVTX")]));

        var asignaciones = new List<AsignacionDto>();
        foreach (var t in tarjetas) asignaciones.Add(await Leer<AsignacionDto>(await Asignar(preparador, t, fecha)));

        Assert.Equal(["AOM 301 1", "AOM 301 2", "AOM 301 3", "AOM 301 4", "ABD 302 1", "ABD 302 2"],
            asignaciones.Select(a => $"{a.Lote!.Prefijo} {a.Lote.Numero} {a.Lote.Posicion}"));
        Assert.Equal(asignaciones.Select(a => a.Secuencia).Order(), asignaciones.Select(a => a.Secuencia));
        Assert.All(asignaciones, a => Assert.Equal("A. Torres", a.Por));
        Assert.Equal(("Kwid", "MEX", "KWID MY26 6A"), (asignaciones[0].Modelo, asignaciones[0].Lote!.Destino, asignaciones[0].Lote!.Version));
    }

    [Fact]
    public async Task La_lista_del_dia_conserva_todo_lo_asignado_aunque_los_carros_avancen()
    {
        // El error que se veía: al asignar uno por uno, los anteriores desaparecían de la lista.
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var inspector = await api.EntrarComoAsync("mcastro");
        var fecha = new DateOnly(2026, 11, 10);
        var tarjetas = Enumerable.Range(5301, 6).Select(n => $"T-{n}").ToList();
        await CrearTarjetasAsync(tarjetas);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("IB", "401", "COL", "LOGAN"), Fila("IB", "402", "COL", "LOGAN")]));

        foreach (var t in tarjetas)
        {
            await Leer<AsignacionDto>(await Asignar(preparador, t, fecha));
            var parcial = await preparador.GetFromJsonAsync<SecuenciaDto>($"/api/secuencia/turno?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);
            Assert.Equal(tarjetas.IndexOf(t) + 1, parcial!.Asignados);
        }
        // Tres carros entran a Soldadura y uno sale al stock: ninguno se va de la lista.
        foreach (var t in tarjetas.Take(3)) await Leer<CarroDto>(await Leer(inspector, t));
        var primero = (await api.EnLaBaseAsync(db => db.Carros.Where(c => c.TarjetaActual == tarjetas[0]).Select(c => c.Cabina).SingleAsync()));
        await Leer<CarroDto>(await VoBo(inspector, primero, "Soldadura"));

        var dia = await preparador.GetFromJsonAsync<SecuenciaDto>($"/api/secuencia/turno?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);

        Assert.Equal((6, 8), (dia!.Asignados, dia.Total));
        Assert.Equal(tarjetas, dia.Carros.Take(6).Select(c => c.Tarjeta));
        Assert.Equal(EstadoEnSecuencial.SalioDeSoldadura, dia.Carros[0].Estado);
        Assert.Equal([UbicacionCarro.Soldadura, UbicacionCarro.Soldadura], dia.Carros.Skip(1).Take(2).Select(c => c.Ubicacion));
        Assert.All(dia.Carros.Take(6), c => Assert.Equal("A. Torres", c.AsignadaPor));
        Assert.All(dia.Carros.Skip(6), c => Assert.Equal(EstadoEnSecuencial.Pendiente, c.Estado));
    }

    [Fact]
    public async Task En_modo_manual_la_tarjeta_va_al_carro_elegido_y_el_automatico_lo_salta()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var fecha = new DateOnly(2026, 11, 11);
        await CrearTarjetasAsync(["T-5401", "T-5402", "T-5403"]);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("AOK", "501", "COL", "KWID MY26 6A")]));
        var cabinas = await api.EnLaBaseAsync(db => db.Carros.Where(c => c.FechaProgramada == fecha).OrderBy(c => c.Secuencia).Select(c => c.Cabina).ToListAsync());

        var manual = await Leer<AsignacionDto>(await Asignar(preparador, "T-5401", fecha, cabinas[0]));
        Assert.Equal(cabinas[0], manual.Cabina);
        var auto = await Leer<AsignacionDto>(await Asignar(preparador, "T-5402", fecha));
        Assert.Equal(cabinas[1], auto.Cabina);

        var repetido = await Error(await Asignar(preparador, "T-5403", fecha, cabinas[0]));
        Assert.Equal("tarjeta.carroYaPaso", repetido.Codigo);
        var noExiste = await Asignar(preparador, "T-5403", fecha, "00000");
        Assert.Equal(HttpStatusCode.NotFound, noExiste.StatusCode);
    }

    [Fact]
    public async Task Sin_secuencial_para_la_fecha_o_ya_completo_lo_dice_claramente()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        await CrearTarjetasAsync(["T-5501", "T-5502"]);
        var fecha = new DateOnly(2026, 11, 12);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("ABB", "601", "ECU", "4X4", 1)]));
        await Leer<AsignacionDto>(await Asignar(preparador, "T-5501", fecha));

        var completo = await Error(await Asignar(preparador, "T-5502", fecha));
        Assert.Equal("tarjeta.secuencialCompleto", completo.Codigo);
        Assert.Equal("2026-11-12", completo.Datos["fecha"]);
    }

    [Fact]
    public async Task La_tarjeta_sigue_con_su_carro_al_stock_y_en_pintura_se_confirma_el_chasis()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var soldadura = await api.EntrarComoAsync("mcastro");
        var pintura = await api.EntrarComoAsync("etorres");
        var fecha = new DateOnly(2026, 11, 13);
        await CrearTarjetasAsync(["T-5601"]);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("ABE", "701", "COL", "HR16 4X2", 2)]));

        var a = await Leer<AsignacionDto>(await Asignar(preparador, "T-5601", fecha));
        var ocupada = await Error(await Asignar(preparador, "T-5601", fecha));
        Assert.Equal(("tarjeta.yaAsignada", a.Cabina), (ocupada.Codigo, ocupada.Datos["cabina"]));

        // Con el Vo. Bo. de Soldadura el carro sale al stock con su tarjeta.
        await Leer<CarroDto>(await Leer(soldadura, "T-5601"));
        var c = await Leer<CarroDto>(await VoBo(soldadura, a.Cabina, "Soldadura"));
        Assert.Equal(("T-5601", UbicacionCarro.StockPintura), (c.Tarjeta, c.Ubicacion));

        // La tarjeta vuelve en la inspección de Pintura: se lee y se confirma el chasís.
        Assert.Equal(a.Cabina, (await Leer<CarroDto>(await Leer(pintura, "T-5601"))).Cabina);
        c = await Leer<CarroDto>(await pintura.PostAsJsonAsync($"/api/carros/{a.Cabina}/confirmar-chasis", new { eventoId = Id(), coincide = true }));
        Assert.Equal(("T-5601", UbicacionCarro.Pintura, true), (c.Tarjeta, c.Ubicacion, c.ChasisConfirmado));
    }

    // ---------------------------------------------------------------- Descripción del defecto

    [Fact]
    public async Task La_descripcion_opcional_viaja_con_el_defecto_hasta_garantia()
    {
        var (cabina, tarjeta) = await api.CrearCarroAsync();
        var operario = await api.EntrarComoAsync("jperez");
        var inspector = await api.EntrarComoAsync("mcastro");
        await Leer<CarroDto>(await Leer(inspector, tarjeta));

        var c = await Leer<CarroDto>(await operario.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "proyección de soldadura", descripcion = "  chispa grande cerca del marco  " }));
        Assert.Equal("chispa grande cerca del marco", c.Defectos.Single().Descripcion);
        c = await Leer<CarroDto>(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "SUP", celda = "1A", problema = "deformación de chapa", descripcion = "" }));
        Assert.Null(c.Defectos.Single(d => d.Pieza == "SUP").Descripcion);

        var larga = await Error(await inspector.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "SUP", celda = "1A", problema = "deformación de chapa", descripcion = new string('x', 301) }));
        Assert.Equal(("defecto.descripcionLarga", "300"), (larga.Codigo, larga.Datos["maximo"]));

        var garantia = await api.EntrarComoAsync("cmejia");
        var hoja = await garantia.GetFromJsonAsync<GarantiaDto>($"/api/garantia/{cabina}", ApiFixture.Json);
        Assert.Contains(hoja!.Carro.Defectos, d => d.Descripcion == "chispa grande cerca del marco");
    }

    // ---------------------------------------------------------------- Predicción por lote

    // Carros certificados con su lote, directo en la base: la historia contra la que se compara.
    private async Task SembrarHistoriaAsync(string modelo, string version, string destino, int carros, Func<int, bool> conRayon, int desde)
    {
        var hora = api.Reloj.Ahora.AddDays(-2);
        Usuario U(Rol rol, BaseLinea? b, string ini, string? puesto = null) => new(Guid.NewGuid(), ini, ini, rol, b, puesto);
        var inspS = U(Rol.Inspector, BaseLinea.Soldadura, "MC");
        var inspP = U(Rol.Inspector, BaseLinea.Pintura, "ET");
        var recP = U(Rol.Recuperador, BaseLinea.Pintura, "CG", "R-P1");
        var control = U(Rol.ControlFinal, BaseLinea.ControlesFinales, "DM");
        await api.EnLaBaseAsync(async db =>
        {
            for (var i = 0; i < carros; i++)
            {
                var n = desde + i;
                var c = new Carro(n.ToString(), $"9FBHS{n:D12}", modelo, "Blanco Glacial", n, $"44{n:D6}", DateOnly.FromDateTime(hora.Date));
                c.Programar(LoteSecuencial.Crear(DateOnly.FromDateTime(hora.Date), "A", "HIS", (n / 4).ToString(), destino, version, 4), n % 4 + 1);
                c.AsignarTarjeta($"T-{n % 10000:D4}", U(Rol.Preparador, BaseLinea.Soldadura, "AT"), hora);
                c.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, inspS, hora);
                c.ConfirmarChasis(inspP, true, hora);
                if (conRayon(i))
                {
                    var d = c.RegistrarDefecto(Guid.NewGuid(), BaseLinea.Pintura, Ubicacion.EnPieza("PTI", "2B"), "rayón", inspP, hora);
                    c.Escanear(recP, hora);
                    c.RecuperarDefecto(d.Id, recP, hora);
                    c.ValidarDefecto(d.Id, inspP, hora);
                }
                c.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, inspP, hora);
                c.DarVoBo(Recuadro.Motor, Resultado.Ok, null, "M-1", control, hora);
                c.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, "4F2A", control, hora);
                c.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Ensamble, "LM"), hora);
                foreach (var r in Recuadros.ControlesFinales) c.DarVoBo(r, Resultado.Ok, null, null, control, hora);
                c.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, U(Rol.Inspector, BaseLinea.Madc, "PA"), hora);
                c.Certificar(U(Rol.PagadorFinal, BaseLinea.Madc, "SV"), [.. Reglas.ChequeoAntesDeEntregar], hora);
                db.Carros.Add(c);
            }
            return await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task La_prediccion_por_lote_dice_que_suele_fallar_en_carros_iguales()
    {
        Hora(21, 10, 10, 7);
        await SembrarHistoriaAsync("Kwid", "KWID MY26 6A", "MEX", 30, i => i % 5 < 2, 81000);  // 12 de 30 con rayón en la puerta trasera
        await SembrarHistoriaAsync("Duster", "HR16 4X2", "COL", 30, _ => false, 81100);
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var fecha = new DateOnly(2026, 10, 22);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A",
            [Fila("AOM", "900", "MEX", "KWID MY26 6A"), Fila("ABB", "900", "COL", "4X4"), Fila("IS", "900", "COL", "SANDERO")]));

        var lotes = await supervisor.GetFromJsonAsync<LotesDelDiaDto>($"/api/tablero/lotes?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);

        var kwid = lotes!.Lotes.Single(l => l.Prefijo == "AOM").Perfil;
        Assert.Equal((Comparado.VersionYDestino, 30, 40.0, NivelRiesgo.Alto), (kwid.Comparado, kwid.Carros, kwid.PorcentajeConDefectos, kwid.Nivel));
        var primero = kwid.Problemas[0];
        Assert.Equal((BaseLinea.Pintura, "rayón", "PTI", 40.0), (primero.Base, primero.Problema, primero.Donde, primero.Porcentaje));
        // El 4X4 no tiene historia propia: se compara con el modelo (los 30 Duster sin defectos).
        var duster = lotes.Lotes.Single(l => l.Prefijo == "ABB").Perfil;
        Assert.Equal((Comparado.Modelo, 0.0, NivelRiesgo.Bajo), (duster.Comparado, duster.PorcentajeConDefectos, duster.Nivel));
        Assert.Equal(NivelRiesgo.SinDatos, lotes.Lotes.Single(l => l.Prefijo == "IS").Perfil.Nivel);

        // El operario ve lo mismo al abrir un carro del lote.
        var cabina = await api.EnLaBaseAsync(db => db.Carros.Where(c => c.FechaProgramada == fecha && c.Prefijo == "AOM").Select(c => c.Cabina).FirstAsync());
        var operario = await api.EntrarComoAsync("jperez");
        var perfil = await operario.GetFromJsonAsync<PerfilDto>($"/api/carros/{cabina}/perfil", ApiFixture.Json);
        Assert.Equal("rayón", perfil!.Problemas[0].Problema);
        Assert.Equal(HttpStatusCode.Forbidden, (await operario.GetAsync($"/api/tablero/lotes?fecha={fecha:yyyy-MM-dd}")).StatusCode);
    }

    // ---------------------------------------------------------------- Resumen del turno

    [Fact]
    // El 1 de diciembre no hay datos de las otras pruebas en los 15 días anteriores: los pendientes al cierre son solo los de aquí.
    public async Task El_resumen_del_turno_cuenta_lo_que_paso_en_ese_turno()
    {
        var fecha = new DateOnly(2026, 12, 1);
        Hora(1, 12, 6, 0);
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var inspector = await api.EntrarComoAsync("mcastro");
        var operario = await api.EntrarComoAsync("jperez");
        var recuperador = await api.EntrarComoAsync("rgomez");
        await CrearTarjetasAsync(["T-5811", "T-5812"]);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", [Fila("ABB", "950", "COL", "4X4"), Fila("IB", "950", "COL", "LOGAN")]));
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "B", [Fila("AOM", "950", "MEX", "KWID MY26 6A")]));

        var a = await Leer<AsignacionDto>(await Asignar(preparador, "T-5811", fecha));
        var b = await Leer<AsignacionDto>(await Asignar(preparador, "T-5812", fecha));
        Hora(1, 12, 6, 5);
        await Leer<CarroDto>(await Leer(inspector, "T-5811"));
        await Leer<CarroDto>(await Leer(inspector, "T-5812"));
        var c = await Leer<CarroDto>(await operario.PostAsJsonAsync($"/api/carros/{a.Cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "TRA", celda = "1A", problema = "deformación de chapa" }));
        var reporte = c.Defectos.Single();
        await Leer<CarroDto>(await inspector.PostAsJsonAsync($"/api/defectos/{reporte.Id}/confirmar", new { eventoId = Id() }));
        await Leer<CarroDto>(await inspector.PostAsJsonAsync($"/api/carros/{b.Cabina}/defectos",
            new { eventoId = Id(), @base = "Soldadura", pieza = "TRA", celda = "2A", problema = "deformación de chapa" }));
        var llamado = (await supervisor.GetFromJsonAsync<List<Linea.LlamadoDto>>("/api/llamados?base=Soldadura", ApiFixture.Json))!.First(l => l.Cabina == a.Cabina);
        Hora(1, 12, 6, 15);
        (await supervisor.PostAsJsonAsync($"/api/llamados/{llamado.Id}/atender", new { eventoId = Id() })).EnsureSuccessStatusCode();
        Hora(1, 12, 6, 25);
        await Leer<CarroDto>(await Leer(recuperador, "T-5811"));
        await Leer<CarroDto>(await recuperador.PostAsJsonAsync($"/api/defectos/{reporte.Id}/recuperar", new { eventoId = Id() }));
        Hora(1, 12, 6, 31);
        await Leer<CarroDto>(await inspector.PostAsJsonAsync($"/api/defectos/{reporte.Id}/validar", new { eventoId = Id() }));

        Hora(1, 12, 14, 30);
        supervisor = await api.EntrarComoAsync("supervision.turno");
        var r = await supervisor.GetFromJsonAsync<ResumenTurnoDto>($"/api/tablero/resumen?fecha={fecha:yyyy-MM-dd}&turno=A", ApiFixture.Json);

        Assert.Equal(("A", false), (r!.Turno, r.EnCurso));
        Assert.Equal((8, 2, 0), (r.Planeados, r.Asignados, r.Certificados));
        Assert.Equal(2, r.Defectos);
        Assert.Equal(new ConteoBaseDto(BaseLinea.Soldadura, 2), Assert.Single(r.PorBase));
        Assert.Equal(new ProblemaTurnoDto(BaseLinea.Soldadura, "deformación de chapa", "TRA", 2), r.Repetidos[0]);
        Assert.Equal(20.0, r.MinutosRecuperacion);   // reportado 6:05, recuperado 6:25
        Assert.Equal(6.0, r.MinutosValidacion);      // recuperado 6:25, validado 6:31
        Assert.Equal(new ConteoBaseDto(BaseLinea.Soldadura, 1), Assert.Single(r.PendientesAlCierre, p => p.Base == BaseLinea.Soldadura));
        Assert.Equal((1, 1, 10.0), (r.Llamados, r.LlamadosAtendidos, r.MinutosEsperaLlamado));

        // Sin fecha: el turno que está corriendo.
        var ahora = await supervisor.GetFromJsonAsync<ResumenTurnoDto>("/api/tablero/resumen", ApiFixture.Json);
        Assert.Equal(("B", true, 4), (ahora!.Turno, ahora.EnCurso, ahora.Planeados));
    }

    // ---------------------------------------------------------------- Un turno completo

    [Fact]
    public async Task Un_turno_completo_con_el_secuencial_de_la_foto_de_base_rodante_a_certificacion()
    {
        var fecha = new DateOnly(2026, 11, 4);
        var reloj = new DateTimeOffset(2026, 11, 4, 5, 5, 0, Bogota);
        void Paso() => api.Reloj.Ahora = reloj = reloj.AddSeconds(7);
        api.Reloj.Ahora = reloj;

        var supervisor = await api.EntrarComoAsync("supervision.turno");
        var preparador = await api.EntrarComoAsync("atorres");
        var operario = await api.EntrarComoAsync("jperez");
        var inspS = await api.EntrarComoAsync("mcastro");
        var recS = await api.EntrarComoAsync("rgomez");
        var inspP = await api.EntrarComoAsync("etorres");
        var recP = await api.EntrarComoAsync("cguiza");
        var inspE = await api.EntrarComoAsync("lmunoz");
        var recE = await api.EntrarComoAsync("apena");
        var control = await api.EntrarComoAsync("dmesa");
        var recM = await api.EntrarComoAsync("lrios");
        var inspM = await api.EntrarComoAsync("parango");
        var pagador = await api.EntrarComoAsync("svelez");

        var tarjetas = Enumerable.Range(1, 40).Select(n => $"T-{9000 + n}").ToList();
        await CrearTarjetasAsync(tarjetas);
        await Leer<CargaSecuencialDto>(await Cargar(supervisor, fecha, "A", SecuencialDeLaFoto.Cuerpo()));

        var conDescripcion = 0;
        var defectos = 0;
        var certificados = new List<string>();
        var n = 0;
        while (n < 181)
        {
            // Una vuelta de las 40 tarjetas: base rodante asigna, Soldadura trabaja y da el Vo. Bo.; al final se certifican y vuelven.
            var ola = new List<(string Cabina, string Tarjeta, int I)>();
            foreach (var t in tarjetas)
            {
                if (n + ola.Count >= 181) break;
                Paso();
                var a = await Leer<AsignacionDto>(await Asignar(preparador, t, fecha));
                ola.Add((a.Cabina, t, n + ola.Count));
            }
            var lista = await preparador.GetFromJsonAsync<SecuenciaDto>($"/api/secuencia/turno?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);
            Assert.Equal(n + ola.Count, lista!.Asignados);

            foreach (var (cabina, t, i) in ola)
            {
                Paso(); await Leer<CarroDto>(await Leer(inspS, t));
                if (i % 4 == 0)
                {
                    var texto = i % 8 == 0 ? $"carro {i}: chispa en el borde" : null;
                    Paso();
                    var c = await Leer<CarroDto>(await operario.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
                        new { eventoId = Id(), @base = "Soldadura", pieza = "LDER", celda = "2B", problema = "proyección de soldadura", descripcion = texto }));
                    var d = c.Defectos.Single();
                    Assert.Equal(texto, d.Descripcion);
                    if (texto is not null) conDescripcion++;
                    defectos++;
                    Paso(); await Leer<CarroDto>(await inspS.PostAsJsonAsync($"/api/defectos/{d.Id}/confirmar", new { eventoId = Id() }));
                    Paso(); await Leer<CarroDto>(await Leer(recS, t));
                    Paso(); await Leer<CarroDto>(await recS.PostAsJsonAsync($"/api/defectos/{d.Id}/recuperar", new { eventoId = Id() }));
                    Paso(); await Leer<CarroDto>(await inspS.PostAsJsonAsync($"/api/defectos/{d.Id}/validar", new { eventoId = Id() }));
                }
                Paso();
                var salida = await Leer<CarroDto>(await VoBo(inspS, cabina, "Soldadura"));
                Assert.Equal((t, UbicacionCarro.StockPintura), (salida.Tarjeta, salida.Ubicacion));
            }

            // El resto de la línea: la tarjeta vuelve en Pintura (se confirma el chasís), Ensamble, controles, MADC y certificación.
            foreach (var (cabina, t, i) in ola)
            {
                Paso(); await Leer<CarroDto>(await Leer(inspP, t));
                Paso();
                var c = await Leer<CarroDto>(await inspP.PostAsJsonAsync($"/api/carros/{cabina}/confirmar-chasis", new { eventoId = Id(), coincide = true }));
                Assert.Equal((t, UbicacionCarro.Pintura), (c.Tarjeta, c.Ubicacion));
                if (i % 6 == 1)
                {
                    Paso();
                    c = await Leer<CarroDto>(await inspP.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
                        new { eventoId = Id(), @base = "Pintura", pieza = "PTI", celda = "3C", problema = "rayón", descripcion = "rayón fino junto a la manija" }));
                    var d = c.Defectos.Single(x => x.Base == BaseLinea.Pintura);
                    defectos++; conDescripcion++;
                    Paso(); await Leer<CarroDto>(await Leer(recP, t));
                    Paso(); await Leer<CarroDto>(await recP.PostAsJsonAsync($"/api/defectos/{d.Id}/recuperar", new { eventoId = Id() }));
                    Paso(); await Leer<CarroDto>(await inspP.PostAsJsonAsync($"/api/defectos/{d.Id}/validar", new { eventoId = Id() }));
                }
                Paso(); await Leer<CarroDto>(await VoBo(inspP, cabina, "Pintura"));

                Paso(); await Leer<CarroDto>(await Leer(inspE, t));
                if (i % 13 == 2)
                {
                    Paso();
                    c = await Leer<CarroDto>(await inspE.PostAsJsonAsync($"/api/carros/{cabina}/defectos",
                        new { eventoId = Id(), @base = "Ensamble", sistema = "cableados", problema = "mal montado" }));
                    var d = c.Defectos.Single(x => x.Base == BaseLinea.Ensamble);
                    defectos++;
                    Paso(); await Leer<CarroDto>(await Leer(recE, t));
                    Paso(); await Leer<CarroDto>(await recE.PostAsJsonAsync($"/api/defectos/{d.Id}/recuperar", new { eventoId = Id() }));
                    Paso(); await Leer<CarroDto>(await inspE.PostAsJsonAsync($"/api/defectos/{d.Id}/validar", new { eventoId = Id() }));
                }
                Paso(); await Leer<CarroDto>(await control.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Motor", new { eventoId = Id(), resultado = "Ok", datos = $"M-{i:D5}" }));
                Paso(); await Leer<CarroDto>(await control.PostAsJsonAsync($"/api/carros/{cabina}/vobo/Llaves", new { eventoId = Id(), resultado = "Ok", datos = "4F2A;4F2A" }));
                Paso(); await Leer<CarroDto>(await VoBo(inspE, cabina, "Ensamble"));

                var nok = i % 17 == 5;
                foreach (var recuadro in new[] { "Pev", "Alineacion", "Rodaje", "Pista", "Guaje", "Pesd", "Vigilancia" })
                {
                    Paso();
                    var esNok = nok && recuadro == "Guaje";
                    c = await Leer<CarroDto>(await VoBo(control, cabina, recuadro, esNok ? "Nok" : "Ok", esNok ? "fuga de líquido" : null));
                }
                Assert.Equal(UbicacionCarro.Madc, c.Ubicacion);
                if (nok)
                {
                    var pendiente = c.Defectos.Single(x => x.Base == BaseLinea.Madc);
                    defectos++;
                    Paso(); await Leer<CarroDto>(await Leer(recM, t));
                    Paso();
                    await Leer<CarroDto>(await recM.PostAsJsonAsync($"/api/carros/{cabina}/ficha", new
                    {
                        eventoId = Id(), sistema = pendiente.Sistema,
                        chequeo = new { retoqueHecho = true, controlRealizado = true, sinDanosAlrededor = true },
                        piezasIntervenidas = new[] { "racor" },
                    }));
                    Paso(); await Leer<CarroDto>(await inspM.PostAsJsonAsync($"/api/defectos/{pendiente.Id}/validar", new { eventoId = Id() }));
                }
                Paso(); await Leer<CarroDto>(await VoBo(inspM, cabina, "Madc"));
                Paso();
                var cert = await Leer<CertificadoDto>(await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
                    new { eventoId = Id(), contrasena = ApiFixture.Contrasena, chequeo = Reglas.ChequeoAntesDeEntregar.ToArray() }));
                Assert.Equal(t, cert.TarjetaLiberada);
                certificados.Add(cabina);
            }
            n += ola.Count;
        }

        // Los 181 carros del secuencial quedaron certificados, en orden, y todas las tarjetas volvieron libres.
        Assert.Equal(181, certificados.Count);
        var dia = await preparador.GetFromJsonAsync<SecuenciaDto>($"/api/secuencia/turno?fecha={fecha:yyyy-MM-dd}", ApiFixture.Json);
        Assert.Equal((181, 181), (dia!.Total, dia.Asignados));
        Assert.All(dia.Carros, c => Assert.Equal(EstadoEnSecuencial.SalioDeSoldadura, c.Estado));
        Assert.All(dia.Carros, c => Assert.StartsWith("T-90", c.Tarjeta));
        Assert.Equal(certificados, dia.Carros.Select(c => c.Cabina));
        var ocupadas = await api.EnLaBaseAsync(db => db.Tarjetas.CountAsync(t => t.Numero.StartsWith("T-90") && t.Estado != EstadoTarjeta.Libre));
        Assert.Equal(0, ocupadas);

        // Lo que se escribió quedó guardado, y cada hoja certificada está íntegra.
        var guardadas = await api.EnLaBaseAsync(db => db.Defectos.CountAsync(d => d.Descripcion != null && certificados.Contains(EF.Property<string>(d, "cabina"))));
        Assert.Equal(conDescripcion, guardadas);
        var garantia = await api.EntrarComoAsync("cmejia");
        foreach (var cabina in certificados.Where((_, i) => i % 20 == 0))
            Assert.Equal("integro", (await garantia.GetFromJsonAsync<IntegridadDto>($"/api/garantia/{cabina}/verificar", ApiFixture.Json))!.Estado);

        // El resumen del turno cuadra con lo que se hizo.
        api.Reloj.Ahora = new DateTimeOffset(2026, 11, 4, 14, 0, 0, Bogota);
        supervisor = await api.EntrarComoAsync("supervision.turno");
        var r = await supervisor.GetFromJsonAsync<ResumenTurnoDto>($"/api/tablero/resumen?fecha={fecha:yyyy-MM-dd}&turno=A", ApiFixture.Json);
        Assert.Equal((181, 181, 181), (r!.Planeados, r.Asignados, r.Certificados));
        Assert.Equal(defectos, r.Defectos);
        Assert.All(r.PendientesAlCierre, p => Assert.True(p.Base != BaseLinea.Soldadura || p.Cantidad >= 0));
    }
}
