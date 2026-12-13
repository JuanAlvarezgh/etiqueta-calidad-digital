using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Etiqueta.Api.Administracion;
using Etiqueta.Api.Comun;
using Etiqueta.Api.Sesion;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Api.Pruebas;

[Collection("api")]
public class AdministracionPruebas(ApiFixture api) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        api.PonerHora(18, 55);
        await api.CrearPersonalAsync();
        await api.CrearUsuarioAsync("admin.ti", "Administración TI", "TI", Rol.Administrador);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static object Evento() => new { eventoId = Guid.CreateVersion7() };

    private async Task<HttpClient> EntrarAsync(string usuario, string clave, string dispositivo = "prueba")
    {
        var cliente = api.Cliente();
        var r = await cliente.PostAsJsonAsync("/api/sesion", new PeticionSesion(usuario, clave, "es", dispositivo));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return cliente;
    }

    private static async Task<string> CodigoAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString()!;

    private async Task<ClaveTemporalDto> CrearAsync(HttpClient admin, string usuario, string iniciales, Rol rol, BaseLinea? base_, string? puesto)
    {
        var r = await admin.PostAsJsonAsync("/api/admin/usuarios", new
        {
            eventoId = Guid.CreateVersion7(), usuario, nombre = $"Persona {iniciales}", iniciales, rol = rol.ToString(),
            @base = base_?.ToString(), puesto, idioma = "es",
        });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ClaveTemporalDto>(ApiFixture.Json))!;
    }

    // ---------------------------------------------------------------- Personas

    [Fact]
    public async Task Una_persona_nueva_entra_con_la_clave_temporal_y_la_cambia_antes_de_trabajar()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        var nueva = await CrearAsync(admin, "rnueva", "RN", Rol.Recuperador, BaseLinea.Soldadura, "R-S9");
        Assert.Equal("R-S9", nueva.Usuario.Sello);
        Assert.True(nueva.Usuario.DebeCambiarClave);

        var persona = await EntrarAsync("rnueva", nueva.ClaveTemporal);
        var bloqueada = await persona.GetAsync("/api/colas/recuperacion");
        Assert.Equal(HttpStatusCode.Forbidden, bloqueada.StatusCode);
        Assert.Equal("sesion.debeCambiarClave", await CodigoAsync(bloqueada));

        var corta = await persona.PostAsJsonAsync("/api/sesion/clave", new PeticionClave(nueva.ClaveTemporal, "corta1"));
        Assert.Equal("sesion.claveCorta", await CodigoAsync(corta));

        var cambio = await persona.PostAsJsonAsync("/api/sesion/clave", new PeticionClave(nueva.ClaveTemporal, "otra-clave-2026"));
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.False((await cambio.Content.ReadFromJsonAsync<SesionDto>())!.DebeCambiarClave);
        Assert.Equal(HttpStatusCode.OK, (await persona.GetAsync("/api/colas/recuperacion")).StatusCode);

        // La clave temporal ya no sirve; la nueva sí.
        var vieja = await api.Cliente().PostAsJsonAsync("/api/sesion", new PeticionSesion("rnueva", nueva.ClaveTemporal, "es", "prueba"));
        Assert.Equal(HttpStatusCode.Unauthorized, vieja.StatusCode);
        await EntrarAsync("rnueva", "otra-clave-2026");
    }

    [Fact]
    public async Task Dos_personas_activas_no_comparten_sello()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        var recuperador = await admin.PostAsJsonAsync("/api/admin/usuarios", new
        {
            eventoId = Guid.CreateVersion7(), usuario = "otro.rs1", nombre = "Otro", iniciales = "OR", rol = "Recuperador", @base = "Soldadura", puesto = "R-S1", idioma = "es",
        });
        Assert.Equal(422, (int)recuperador.StatusCode);
        Assert.Equal("usuario.selloRepetido", await CodigoAsync(recuperador));

        var inspector = await admin.PostAsJsonAsync("/api/admin/usuarios", new
        {
            eventoId = Guid.CreateVersion7(), usuario = "otro.mc", nombre = "Otro", iniciales = "MC", rol = "Inspector", @base = "Pintura", idioma = "es",
        });
        Assert.Equal("usuario.selloRepetido", await CodigoAsync(inspector));

        var sinBase = await admin.PostAsJsonAsync("/api/admin/usuarios", new
        {
            eventoId = Guid.CreateVersion7(), usuario = "otro.op", nombre = "Otro", iniciales = "OO", rol = "Operario", idioma = "es",
        });
        Assert.Equal("usuario.base", await CodigoAsync(sinBase));
    }

    [Fact]
    public async Task Solo_administracion_entra_a_administracion()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Cliente().GetAsync("/api/admin/usuarios")).StatusCode);
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        Assert.Equal(HttpStatusCode.Forbidden, (await supervisor.GetAsync("/api/admin/usuarios")).StatusCode);
        var admin = await api.EntrarComoAsync("admin.ti");
        var lista = await admin.GetFromJsonAsync<List<UsuarioAdminDto>>("/api/admin/usuarios", ApiFixture.Json);
        Assert.Contains(lista!, u => u.Usuario == "rgomez" && u.Sello == "R-S1");
    }

    [Fact]
    public async Task No_se_desactiva_ni_se_restablece_la_propia_cuenta()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        Assert.Equal("usuario.noUnoMismo", await CodigoAsync(await admin.PostAsJsonAsync("/api/admin/usuarios/admin.ti/desactivar", Evento())));
        Assert.Equal("usuario.noUnoMismo", await CodigoAsync(await admin.PostAsJsonAsync("/api/admin/usuarios/admin.ti/restablecer-clave", Evento())));
    }

    // ---------------------------------------------------------------- Tarjetas

    [Fact]
    public async Task Programar_una_tarjeta_registra_su_chip_y_desde_ahi_una_copia_no_pasa()
    {
        var admin = await api.EntrarComoAsync("admin.ti");

        // Tarjeta recién impresa que el sistema no conocía: queda dada de alta, libre en el buzón.
        var r = await admin.PostAsJsonAsync("/api/admin/tarjetas/t-0951/chip", new { eventoId = Guid.CreateVersion7(), chip = "04:a2:b3:c4:d5:e6:f7" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var alta = (await r.Content.ReadFromJsonAsync<ChipRegistradoDto>(ApiFixture.Json))!;
        Assert.True(alta.Nueva);
        Assert.Null(alta.Anterior);
        Assert.Equal(new ChipDto("T-0951", "04A2B3C4D5E6F7", EstadoTarjeta.Libre, null), alta.Tarjeta);

        var lista = await admin.GetFromJsonAsync<List<ChipDto>>("/api/admin/tarjetas", ApiFixture.Json);
        Assert.Contains(lista!, t => t.Numero == "T-0951" && t.Chip == "04A2B3C4D5E6F7");

        // Con el chip registrado, una lectura NFC con otro chip es una copia; con el suyo, pasa a la regla de siempre.
        var operario = await api.EntrarComoAsync("jperez");
        var copia = await operario.PostAsJsonAsync("/api/tarjetas/T-0951/lectura", new { eventoId = Guid.CreateVersion7(), uidNfc = "04999999999999" });
        Assert.Equal("tarjeta.chipNoCorresponde", await CodigoAsync(copia));
        var original = await operario.PostAsJsonAsync("/api/tarjetas/T-0951/lectura", new { eventoId = Guid.CreateVersion7(), uidNfc = "04A2B3C4D5E6F7" });
        Assert.Equal("tarjeta.sinCarro", await CodigoAsync(original));
        var porQr = await operario.PostAsJsonAsync("/api/tarjetas/T-0951/lectura", new { eventoId = Guid.CreateVersion7() });
        Assert.Equal("tarjeta.sinCarro", await CodigoAsync(porQr));
    }

    [Fact]
    public async Task Un_chip_no_se_registra_en_dos_tarjetas_y_uno_nuevo_reemplaza_al_anterior()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0952/chip", new { eventoId = Guid.CreateVersion7(), chip = "04AAAAAAAAAA01" })).StatusCode);

        var repetido = await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0953/chip", new { eventoId = Guid.CreateVersion7(), chip = "04aaaaaaaaaa01" });
        Assert.Equal(422, (int)repetido.StatusCode);
        Assert.Equal("tarjeta.chipEnOtra", await CodigoAsync(repetido));
        Assert.False(await api.EnLaBaseAsync(db => db.Tarjetas.AnyAsync(t => t.Numero == "T-0953")));

        var cambio = await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0952/chip", new { eventoId = Guid.CreateVersion7(), chip = "04AAAAAAAAAA02" });
        var dto = (await cambio.Content.ReadFromJsonAsync<ChipRegistradoDto>(ApiFixture.Json))!;
        Assert.False(dto.Nueva);
        Assert.Equal("04AAAAAAAAAA01", dto.Anterior);
        Assert.Equal("04AAAAAAAAAA02", dto.Tarjeta.Chip);

        // El mismo envío dos veces (doble toque): no se aplica de nuevo.
        var evento = Guid.CreateVersion7();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0954/chip", new { eventoId = evento, chip = "04AAAAAAAAAA03" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0954/chip", new { eventoId = evento, chip = "04AAAAAAAAAA03" })).StatusCode);

        Assert.Equal("tarjeta.chipFormato", await CodigoAsync(await admin.PostAsJsonAsync("/api/admin/tarjetas/T-0955/chip", new { eventoId = Guid.CreateVersion7(), chip = "T-0955" })));
        Assert.Equal("tarjeta.formato", await CodigoAsync(await admin.PostAsJsonAsync("/api/admin/tarjetas/0955/chip", new { eventoId = Guid.CreateVersion7(), chip = "04AAAAAAAAAA04" })));
    }

    [Fact]
    public async Task Solo_administracion_programa_tarjetas()
    {
        var supervisor = await api.EntrarComoAsync("supervision.turno");
        Assert.Equal(HttpStatusCode.Forbidden, (await supervisor.GetAsync("/api/admin/tarjetas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await supervisor.PostAsJsonAsync("/api/admin/tarjetas/T-0956/chip", new { eventoId = Guid.CreateVersion7(), chip = "04AAAAAAAAAA05" })).StatusCode);
    }

    // ---------------------------------------------------------------- Sesiones

    [Fact]
    public async Task Cerrar_una_sesion_la_corta_al_instante_y_las_demas_siguen()
    {
        await api.CrearUsuarioAsync("rdoble", "R. Doble", "RD", Rol.Recuperador, BaseLinea.Pintura, "R-P8");
        var celular = await EntrarAsync("rdoble", ApiFixture.Contrasena, "celular");
        var tableta = await EntrarAsync("rdoble", ApiFixture.Contrasena, "tableta");
        var admin = await api.EntrarComoAsync("admin.ti");

        var abiertas = (await admin.GetFromJsonAsync<List<SesionAdminDto>>("/api/admin/sesiones", ApiFixture.Json))!.Where(s => s.Usuario == "rdoble").ToList();
        Assert.Equal(2, abiertas.Count);
        var deLaTableta = abiertas.Single(s => s.Dispositivo == "tableta");
        var cerrar = await admin.PostAsJsonAsync($"/api/admin/sesiones/{deLaTableta.Id}/cerrar", Evento());
        Assert.Equal(HttpStatusCode.NoContent, cerrar.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await tableta.GetAsync("/api/sesion")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await celular.GetAsync("/api/sesion")).StatusCode);
    }

    [Fact]
    public async Task Desactivar_una_cuenta_cierra_sus_sesiones_y_ya_no_puede_entrar()
    {
        await api.CrearUsuarioAsync("osaliente", "O. Saliente", "OS", Rol.Operario, BaseLinea.Pintura, "puesto 2");
        var operario = await api.EntrarComoAsync("osaliente");
        var admin = await api.EntrarComoAsync("admin.ti");

        var r = await admin.PostAsJsonAsync("/api/admin/usuarios/osaliente/desactivar", Evento());
        Assert.False((await r.Content.ReadFromJsonAsync<UsuarioAdminDto>(ApiFixture.Json))!.Activo);
        Assert.Equal(HttpStatusCode.Unauthorized, (await operario.GetAsync("/api/sesion")).StatusCode);
        var otraVez = await api.Cliente().PostAsJsonAsync("/api/sesion", new PeticionSesion("osaliente", ApiFixture.Contrasena, "es", "prueba"));
        Assert.Equal(HttpStatusCode.Unauthorized, otraVez.StatusCode);

        await admin.PostAsJsonAsync("/api/admin/usuarios/osaliente/activar", Evento());
        await api.EntrarComoAsync("osaliente");
    }

    [Fact]
    public async Task Restablecer_la_clave_cierra_las_sesiones_y_obliga_a_cambiarla()
    {
        await api.CrearUsuarioAsync("iolvido", "I. Olvido", "IO", Rol.Inspector, BaseLinea.Ensamble);
        var inspector = await api.EntrarComoAsync("iolvido");
        var admin = await api.EntrarComoAsync("admin.ti");

        var r = await admin.PostAsJsonAsync("/api/admin/usuarios/iolvido/restablecer-clave", Evento());
        var temporal = (await r.Content.ReadFromJsonAsync<ClaveTemporalDto>(ApiFixture.Json))!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await inspector.GetAsync("/api/sesion")).StatusCode);

        var otra = await EntrarAsync("iolvido", temporal.ClaveTemporal);
        Assert.True((await otra.GetFromJsonAsync<SesionDto>("/api/sesion"))!.DebeCambiarClave);
    }

    // ---------------------------------------------------------------- Catálogos

    [Fact]
    public async Task Un_valor_nuevo_sale_con_sus_traducciones_y_al_desactivarlo_se_va_de_la_linea()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        var r = await admin.PostAsJsonAsync("/api/admin/catalogos/ProblemasPintura",
            new { eventoId = Guid.CreateVersion7(), texto = "piel de naranja", pt = "casca de laranja", en = "orange peel", ko = "오렌지 필", fr = "peau d'orange" });
        var valor = (await r.Content.ReadFromJsonAsync<ValorAdminDto>(ApiFixture.Json))!;

        var operario = await api.EntrarComoAsync("jperez");
        var pintura = await ProblemasPinturaAsync(operario);
        Assert.Equal("piel de naranja", pintura[^1].Texto);
        Assert.Equal("오렌지 필", pintura[^1].Ko);
        Assert.Equal("peau d'orange", pintura[^1].Fr);

        var repetido = await admin.PostAsJsonAsync("/api/admin/catalogos/ProblemasPintura", new { eventoId = Guid.CreateVersion7(), texto = "piel de naranja" });
        Assert.Equal("catalogo.existe", await CodigoAsync(repetido));

        await admin.PutAsJsonAsync($"/api/admin/catalogos/valores/{valor.Id}",
            new { eventoId = Guid.CreateVersion7(), pt = valor.Pt, en = valor.En, ko = valor.Ko, fr = valor.Fr, activo = false });
        Assert.DoesNotContain(await ProblemasPinturaAsync(operario), v => v.Texto == "piel de naranja");
    }

    [Fact]
    public async Task Los_valores_de_arranque_traen_el_frances()
    {
        var operario = await api.EntrarComoAsync("jperez");
        var listas = (await operario.GetFromJsonAsync<List<ListaCatalogoDto>>("/api/catalogos", ApiFixture.Json))!;
        // solo los valores de arranque: otras pruebas agregan valores sin traducir a la misma base
        var iniciales = CatalogosIniciales.Valores.Values.SelectMany(vs => vs.Select(v => v.Texto)).ToHashSet();
        Assert.All(listas.SelectMany(l => l.Valores).Where(v => iniciales.Contains(v.Texto)), v => Assert.False(string.IsNullOrWhiteSpace(v.Fr), v.Texto));
        var soldadura = listas.Single(l => l.Lista == ListaCatalogo.ProblemasSoldadura).Valores;
        Assert.Equal("projection de soudure", soldadura.Single(v => v.Texto == "proyección de soldadura").Fr);
    }

    private static async Task<List<ValorCatalogoDto>> ProblemasPinturaAsync(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<ListaCatalogoDto>>("/api/catalogos", ApiFixture.Json))!
            .Single(l => l.Lista == ListaCatalogo.ProblemasPintura).Valores.ToList();

    [Fact]
    public async Task Una_lista_no_se_queda_sin_valores_y_el_orden_lo_decide_calidad()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        var planes = (await admin.GetFromJsonAsync<List<ValorAdminDto>>("/api/admin/catalogos", ApiFixture.Json))!
            .Where(v => v.Lista == ListaCatalogo.PlanesVigilancia).OrderBy(v => v.Orden).ToList();
        Assert.Equal(3, planes.Count(v => v.Activo));
        try
        {
            foreach (var v in planes.Take(2))
                (await Editar(admin, v, activo: false)).EnsureSuccessStatusCode();
            Assert.Equal("catalogo.ultimoActivo", await CodigoAsync(await Editar(admin, planes[2], activo: false)));

            var alReves = planes.Select(v => v.Id).Reverse().ToArray();
            var orden = await admin.PutAsJsonAsync("/api/admin/catalogos/PlanesVigilancia/orden", new { eventoId = Guid.CreateVersion7(), ids = alReves });
            Assert.Equal(alReves, (await orden.Content.ReadFromJsonAsync<List<ValorAdminDto>>(ApiFixture.Json))!.Select(v => v.Id));
        }
        finally
        {
            foreach (var v in planes) await Editar(admin, v, activo: true);
            await admin.PutAsJsonAsync("/api/admin/catalogos/PlanesVigilancia/orden", new { eventoId = Guid.CreateVersion7(), ids = planes.Select(v => v.Id) });
        }
    }

    private static Task<HttpResponseMessage> Editar(HttpClient admin, ValorAdminDto v, bool activo) =>
        admin.PutAsJsonAsync($"/api/admin/catalogos/valores/{v.Id}", new { eventoId = Guid.CreateVersion7(), pt = v.Pt, en = v.En, ko = v.Ko, fr = v.Fr, activo });

    [Fact]
    public async Task El_chequeo_que_exige_el_pagador_lo_define_calidad()
    {
        var admin = await api.EntrarComoAsync("admin.ti");
        var r = await admin.PostAsJsonAsync("/api/admin/catalogos/ChequeoEntrega",
            new { eventoId = Guid.CreateVersion7(), texto = "presión de llantas verificada", pt = "pressão dos pneus verificada", en = "tyre pressure checked", ko = "타이어 공기압 확인" });
        var nuevo = (await r.Content.ReadFromJsonAsync<ValorAdminDto>(ApiFixture.Json))!;
        try
        {
            var pagador = await api.EntrarComoAsync("svelez");
            var reglas = await pagador.GetFromJsonAsync<ReglasDto>("/api/reglas", ApiFixture.Json);
            Assert.Equal("presión de llantas verificada", reglas!.ChequeoEntrega[^1]);

            var (cabina, _) = await api.CrearCarroAsync(preparar: c => RecorridoApiPruebas.LlevarHastaVoBoMadc(c, api.Reloj.Ahora));
            var conElViejo = await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
                new { eventoId = Guid.CreateVersion7(), contrasena = ApiFixture.Contrasena, chequeo = Reglas.ChequeoAntesDeEntregar.ToArray() });
            Assert.Equal("carro.completeChequeo", await CodigoAsync(conElViejo));

            var conElNuevo = await pagador.PostAsJsonAsync($"/api/carros/{cabina}/certificar",
                new { eventoId = Guid.CreateVersion7(), contrasena = ApiFixture.Contrasena, chequeo = reglas.ChequeoEntrega });
            Assert.Equal(HttpStatusCode.OK, conElNuevo.StatusCode);
        }
        finally
        {
            await Editar(admin, nuevo, activo: false);
        }
    }
}
