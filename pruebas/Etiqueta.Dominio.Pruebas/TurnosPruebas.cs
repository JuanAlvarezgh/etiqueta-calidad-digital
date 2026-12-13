using Etiqueta.Dominio;

namespace Etiqueta.Dominio.Pruebas;

public class TurnosPruebas
{
    private static readonly TimeSpan Bogota = TimeSpan.FromHours(-5);

    private static DateTimeOffset A(int hora, int minuto) => new(2026, 10, 20, hora, minuto, 0, Bogota);

    [Theory]
    [InlineData(4, 59)]
    [InlineData(22, 50)]
    [InlineData(23, 30)]
    [InlineData(0, 0)]
    public void Fuera_de_los_turnos_no_hay_turno(int hora, int minuto)
    {
        Assert.Null(Turnos.En(A(hora, minuto)));
    }

    [Theory]
    [InlineData(5, 0, "A")]
    [InlineData(13, 54, "A")]
    [InlineData(13, 55, "B")]
    [InlineData(22, 49, "B")]
    public void El_turno_se_detecta_con_la_hora(int hora, int minuto, string esperado)
    {
        Assert.Equal(esperado, Turnos.En(A(hora, minuto))!.Id);
    }

    [Fact]
    public void El_turno_B_va_de_las_13_55_a_las_22_50()
    {
        var turno = Turnos.En(A(18, 55))!;

        Assert.Equal(A(13, 55), turno.Inicio);
        Assert.Equal(A(22, 50), turno.Fin);
        Assert.Equal(new DateOnly(2026, 10, 20), turno.Dia);
    }

    [Fact]
    public void Una_hora_UTC_se_convierte_a_la_hora_de_Bogota()
    {
        // 02:30 UTC del 21 de octubre son las 21:30 del 20 en Bogotá: turno B del día 20.
        var turno = Turnos.En(new DateTimeOffset(2026, 10, 21, 2, 30, 0, TimeSpan.Zero))!;

        Assert.Equal("B", turno.Id);
        Assert.Equal(new DateOnly(2026, 10, 20), turno.Dia);
    }

    [Theory]
    [InlineData(23, 30, 21)]
    [InlineData(2, 0, 20)]
    [InlineData(4, 59, 20)]
    public void Fuera_de_turno_la_sesion_dura_hasta_que_empieza_el_turno_A(int hora, int minuto, int diaEsperado)
    {
        var fin = Turnos.FinDeSesion(A(hora, minuto));

        Assert.Equal(new DateTimeOffset(2026, 10, diaEsperado, 5, 0, 0, Bogota), fin);
    }

    [Fact]
    public void En_turno_la_sesion_dura_hasta_el_fin_del_turno()
    {
        Assert.Equal(A(22, 50), Turnos.FinDeSesion(A(18, 55)));
    }

    [Fact]
    public void El_domingo_no_hay_turno_y_la_sesion_dura_hasta_el_lunes_a_las_5()
    {
        var domingo = new DateTimeOffset(2026, 10, 18, 12, 0, 0, Bogota);

        Assert.Null(Turnos.En(domingo));
        Assert.Equal(new DateTimeOffset(2026, 10, 19, 5, 0, 0, Bogota), Turnos.FinDeSesion(domingo));
        Assert.Equal(new DateTimeOffset(2026, 10, 19, 5, 0, 0, Bogota), Turnos.FinDeSesion(new DateTimeOffset(2026, 10, 17, 23, 0, 0, Bogota)));
    }

    [Fact]
    public void El_turno_anterior_al_A_del_lunes_es_el_B_del_sabado()
    {
        var lunesA = Turnos.De(new DateOnly(2026, 10, 19), "A");

        var anterior = Turnos.Anterior(lunesA);

        Assert.Equal(("B", new DateOnly(2026, 10, 17)), (anterior.Id, anterior.Dia));
    }

    [Fact]
    public void Fuera_de_turno_el_ultimo_turno_es_el_B_que_termino()
    {
        Assert.Equal(new DateOnly(2026, 10, 20), Turnos.ActualOUltimo(A(23, 30)).Dia);
        Assert.Equal(new DateOnly(2026, 10, 19), Turnos.ActualOUltimo(A(3, 0)).Dia);
        Assert.Equal("B", Turnos.ActualOUltimo(A(3, 0)).Id);
        // Domingo 18 al mediodía: el último fue el B del sábado 17.
        Assert.Equal(new DateOnly(2026, 10, 17), Turnos.ActualOUltimo(new DateTimeOffset(2026, 10, 18, 12, 0, 0, Bogota)).Dia);
    }

    [Fact]
    public void Lo_normal_se_compara_con_los_turnos_iguales_saltando_domingos()
    {
        var lunesB = Turnos.De(new DateOnly(2026, 10, 19), "B");

        var anteriores = Turnos.AnterioresIguales(lunesB, 2).ToList();

        Assert.Equal([new DateOnly(2026, 10, 17), new DateOnly(2026, 10, 16)], anteriores.Select(t => t.Dia));
        Assert.All(anteriores, t => Assert.Equal("B", t.Id));
    }

    [Fact]
    public void Minutos_transcurridos_y_restantes_del_turno()
    {
        var turno = Turnos.En(A(18, 55))!;

        Assert.Equal(300, turno.Transcurridos(A(18, 55)));
        Assert.Equal(235, turno.Restantes(A(18, 55)));
        Assert.Equal(535, turno.DuracionMinutos);
    }
}
