using System.Security.Cryptography;
using System.Text;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Sembrador;

// Historia sintética de la planta para que el tablero tenga con qué comparar. Cada carro recorre la línea
// a través del dominio real (las mismas reglas que la app), con tiempos laborales y patrones conocidos:
//   P1 escalón: desde el día -2, turno B, la proyección de soldadura se triplica en LDER, puesto 3.
//              (En el documento era desde el día -15; con «lo normal = últimos 20 turnos iguales» un
//              escalón tan viejo ya es lo normal. Detectarlo desde el primer turno es trabajo del CUSUM.)
//   P2 deriva: desde el día -10, el depósito de partículas en SUP sube 5 % por día. La regla simple no lo
//              ve: es el patrón que no se detecta, a propósito.
//   P3 cambio en un modelo: desde el día -5 el Kwid trae otro perfil de defectos en Ensamble (falta la pieza,
//              mal montado). Todos los defectos nuevos son de un solo modelo: el tablero lo dice.
//   P4 cierres en lote: días -20 a -18, el puesto R-S2 cierra todo al final del turno.
//   P5 control negativo: días -8 a -6 salen casi solo Duster, que de por sí tiene más ruidos. Ajustado
//              por la mezcla de modelos no debe alarmar.
//   P6 por lote: el Kwid que va a México trae más rayones en las puertas traseras (Pintura).
//   P7 por lote: el Duster 4X4 trae más deformación de chapa en la parte trasera (Soldadura).
// Los carros salen en lotes de 4 iguales, como en el secuencial de la planta. La tarjeta se cuelga en base
// rodante, se retira en el stock, vuelve en la inspección de Pintura (se confirma el chasís) y se libera al certificar.
// Todo es ficticio: nombres, cabinas, VIN y cifras.
public sealed class Historia
{
    private const double LambdaSoldadura = 0.142, LambdaPintura = 0.0945, LambdaEnsamble = 0.047, ProbabilidadNokControl = 0.0315;

    private static readonly (string, double)[] ProblemasSoldadura =
        [("proyección de soldadura", .30), ("deformación de chapa", .18), ("pestaña deformada", .16), ("punto de soldadura faltante", .14),
         ("desbordamiento de mástico", .12), ("la pieza llegó dañada", .06), ("otro: avisar al supervisor", .04)];
    private static readonly (string, double)[] ProblemasPintura =
        [("depósito de partículas", .35), ("falta de pintura", .15), ("chorreado", .18), ("rayón", .20), ("diferencia de tono", .08), ("otro: avisar al supervisor", .04)];
    private static readonly (string, double)[] ProblemasEnsamble =
        [("falta la pieza", .20), ("mal montado", .30), ("no funciona", .15), ("rayón o golpe", .15), ("ruido", .15), ("otro: avisar al supervisor", .05)];
    private static readonly (string, double)[] Piezas =
        [("LDER", .14), ("LIZO", .14), ("PDD", .10), ("PDI", .10), ("PTD", .08), ("PTI", .08), ("SUP", .10), ("TRA", .08), ("CAP", .07), ("TOR", .06), ("COMP", .05)];
    private static readonly (string, double)[] SistemasEnsamble =
        [("cableados", .20), ("paneles y guarnecidos", .15), ("tablero de bordo", .12), ("faros y stop", .10), ("eléctricos", .10), ("ajustes", .10),
         ("frenos", .05), ("motor y caja", .05), ("radio", .05), ("volante", .04), ("aire acondicionado", .04)];
    private static readonly (Recuadro, double)[] ControlesNok = [(Recuadro.Pista, .35), (Recuadro.Guaje, .30), (Recuadro.Rodaje, .15), (Recuadro.Pesd, .10), (Recuadro.Pev, .05), (Recuadro.Alineacion, .05)];
    private static readonly Dictionary<Recuadro, string[]> Anomalias = new()
    {
        [Recuadro.Pista] = ["ruido", "vibración", "dirección", "frenos"],
        [Recuadro.Guaje] = ["fuga de líquido", "cableado o tubería suelta", "tornillo faltante o sin apriete"],
        [Recuadro.Rodaje] = ["ABS", "frenado delantero", "velocímetro"],
        [Recuadro.Pesd] = ["desviación en la evaluación dinámica"],
        [Recuadro.Pev] = ["códigos de falla"],
        [Recuadro.Alineacion] = ["convergencia delantera"],
    };
    private static readonly string[] NombresOperarios = ["J. Pérez", "A. Rendón", "C. Ospina", "M. Restrepo", "L. Cano", "D. Arias", "S. Muñoz", "V. Peña"];
    private static readonly (TimeOnly Inicio, TimeOnly Fin)[] Pausas = [(new(9, 0), new(9, 15)), (new(11, 30), new(11, 45)), (new(17, 30), new(17, 45)), (new(20, 0), new(20, 15))];

    private readonly Azar azar;
    private readonly Calendario cal;
    private readonly DateTimeOffset ahora;
    private readonly double ahoraLab;
    private readonly DateOnly hoy;
    private readonly int dias;
    private readonly Personal p;
    private readonly List<Llamado> llamados = [];
    private int errores;

    private Historia(int semilla, int dias, DateTimeOffset ahora, Personal personal)
    {
        azar = new Azar(semilla);
        this.ahora = ahora;
        this.dias = dias;
        p = personal;
        hoy = DateOnly.FromDateTime(ahora.ToOffset(Calendario.Bogota).DateTime);
        cal = new Calendario(hoy.AddDays(-(dias * 7 / 6 + 20)), hoy.AddDays(8));
        ahoraLab = cal.Laboral(ahora);
    }

    public static async Task SembrarAsync(ContextoEtiqueta db, UserManager<UsuarioPlanta> usuarios, int semilla, int dias, DateTimeOffset ahora)
    {
        var personal = await Personal.CargarAsync(usuarios);
        var h = new Historia(semilla, dias, ahora, personal);
        var (carros, tarjetas) = h.Simular();
        Console.WriteLine($"Simulados {carros.Count} carros, {carros.Sum(c => c.Defectos.Count)} defectos y {h.llamados.Count} llamados. Reglas que fallaron: {h.errores}.");
        await GuardarAsync(db, carros, tarjetas, h.llamados);
    }

    // ------------------------------------------------------------------ Plan de cada carro

    private sealed class Plan
    {
        public double[] B = new double[10]; // 0 alta, 1 entra a soldadura, 2 Vo. Bo. soldadura, 3 chasís en pintura, 4 Vo. Bo. pintura,
                                            // 5 Vo. Bo. ensamble, 6 fin de controles, 7 entra a MADC, 8 Vo. Bo. MADC, 9 certificación
        public double[] Controles = new double[7];
        public Recuadro? Nok;
        public int Secuencia;
        public string Modelo = "";
        public string Color = "";
        public PlanDelTurno.VersionPlan Version = null!;
        public LoteSecuencial Lote = null!;
        public int Posicion;
        public string? Tarjeta;
        public readonly List<(double T, int Orden, Action<Carro> Accion)> Acciones = [];
        public double Alta => B[0];
        public double Cert => B[9];
    }

    private (List<Carro>, List<Tarjeta>) Simular()
    {
        var planes = PlanearCertificaciones();

        var ordenados = planes.Where(x => x.Alta > 0).OrderBy(x => x.Alta).ToList();
        var secuencia = 40000;
        foreach (var x in ordenados) x.Secuencia = secuencia++;
        ArmarLotes(ordenados);

        // Carros que todavía no entran a la línea: solo los próximos de la secuencia, sin tarjeta.
        var enLinea = ordenados.Where(x => x.Alta <= ahoraLab).ToList();
        var porEntrar = ordenados.Where(x => x.Alta > ahoraLab).Take(160).ToList();

        var tarjetas = AsignarTarjetas(enLinea);
        var porNumero = tarjetas.ToDictionary(t => t.Numero);
        var carros = new List<Carro>();
        foreach (var x in enLinea)
        {
            var carro = NuevoCarro(x);
            ProgramarRecorrido(x);
            var ultima = x.Alta;
            foreach (var (t, _, accion) in x.Acciones.OrderBy(a => a.T).ThenBy(a => a.Orden))
            {
                if (t > ahoraLab) break;
                try { accion(carro); ultima = t; }
                catch (ReglaDeNegocioException e)
                {
                    if (errores++ < 5) Console.WriteLine($"  regla en la cabina {carro.Cabina}: {e.Message}");
                }
            }
            // La tarjeta de un carro que sigue en la línea se leyó por última vez en su último registro.
            if (carro.TarjetaActual is { } actual) porNumero[actual].RegistrarLectura(cal.Instante(ultima));
            carros.Add(carro);
        }
        foreach (var x in porEntrar) carros.Add(NuevoCarro(x));

        GenerarLlamadosDeTurno();
        return (carros, tarjetas);
    }

    // Carros por turno ~ Normal(118, 4) entre 105 y 125, certificados de forma pareja fuera de las pausas.
    // Uno de cada cinco turnos tiene un paro de 10 a 40 minutos sin certificaciones.
    private List<Plan> PlanearCertificaciones()
    {
        var planes = new List<Plan>();
        var indiceHoy = cal.DiasHabiles.ToList().FindIndex(d => d >= hoy);
        var diasACertificar = cal.DiasHabiles.Skip(Math.Max(0, indiceHoy - dias)).Take(dias + 4);
        foreach (var dia in diasACertificar)
        {
            foreach (var (inicio, fin) in new[] { (new TimeOnly(5, 0), new TimeOnly(13, 55)), (new TimeOnly(13, 55), new TimeOnly(22, 50)) })
            {
                var desde = new DateTimeOffset(dia.ToDateTime(inicio), Calendario.Bogota);
                var hasta = new DateTimeOffset(dia.ToDateTime(fin), Calendario.Bogota);
                var n = Math.Clamp((int)Math.Round(azar.Normal(118, 4)), 105, 125);

                var bloqueados = Pausas.Select(pz => (new DateTimeOffset(dia.ToDateTime(pz.Inicio), Calendario.Bogota), new DateTimeOffset(dia.ToDateTime(pz.Fin), Calendario.Bogota))).ToList();
                if (azar.Probabilidad(0.2))
                {
                    var paro = desde.AddMinutes(azar.Uniforme(60, 450));
                    bloqueados.Add((paro, paro.AddMinutes(azar.Uniforme(10, 40))));
                }
                var libres = Enumerable.Range(6, (int)(hasta - desde).TotalMinutes - 8).Select(m => desde.AddMinutes(m))
                    .Where(t => !bloqueados.Any(b => t >= b.Item1 && t < b.Item2)).ToList();
                var paso = libres.Count / (double)n;
                for (var i = 0; i < n; i++)
                {
                    var k = (int)Math.Clamp(i * paso + azar.Uniforme(0, paso * 0.9), 0, libres.Count - 1);
                    var cert = libres[k].AddSeconds(azar.Uniforme(0, 59));
                    planes.Add(PlanHaciaAtras(cal.Laboral(cert)));
                }
            }
        }
        return planes;
    }

    // Las etapas se calculan desde la certificación hacia atrás, en minutos laborales.
    private Plan PlanHaciaAtras(double cert)
    {
        var x = new Plan();
        x.Nok = azar.Probabilidad(ProbabilidadNokControl) ? azar.Elegir(ControlesNok) : null;
        var firma = azar.Uniforme(5, 15);
        var madc = x.Nok is null ? azar.Uniforme(5, 15) : azar.Uniforme(30, 90);
        var cola = azar.LogNormal(20, 60);
        var controles = Enumerable.Range(0, 7).Select(_ => azar.Uniforme(8, 15)).ToArray();
        var duraciones = new[] { azar.Uniforme(10, 20), azar.Uniforme(100, 140), azar.Uniforme(180, 300), azar.Uniforme(120, 180), azar.Uniforme(420, 540) };

        x.B[9] = cert;
        x.B[8] = cert - firma;
        x.B[7] = x.B[8] - madc;
        x.B[6] = x.B[7] - cola;
        x.B[5] = x.B[6] - controles.Sum();
        for (var i = 0; i < 7; i++) x.Controles[i] = x.B[5] + controles.Take(i + 1).Sum();
        x.B[4] = x.B[5] - duraciones[4];
        x.B[3] = x.B[4] - duraciones[3];
        x.B[2] = x.B[3] - duraciones[2];
        x.B[1] = x.B[2] - duraciones[1];
        x.B[0] = x.B[1] - duraciones[0];
        return x;
    }

    // Lotes de 4 carros iguales, en el orden de la secuencia y sin cruzar de un turno a otro, como en la hoja
    // del secuencial. La versión sigue la mezcla de la planta, salvo en P5 (casi solo Duster).
    private void ArmarLotes(List<Plan> ordenados)
    {
        var numeros = PlanDelTurno.PrimerLote();
        (string Dia, string Turno) Clave(Plan x)
        {
            var t = cal.Instante(x.Alta);
            return (DateOnly.FromDateTime(t.ToOffset(Calendario.Bogota).DateTime).ToString("yyyy-MM-dd"), Calendario.TurnoDe(t) ?? "A");
        }
        for (var i = 0; i < ordenados.Count;)
        {
            var clave = Clave(ordenados[i]);
            var n = 1;
            while (n < PlanDelTurno.CarrosPorLote && i + n < ordenados.Count && Clave(ordenados[i + n]) == clave) n++;
            var dia = DateOnly.Parse(clave.Dia);
            var p5 = cal.DiaRelativo(cal.Instante(ordenados[i].Alta), hoy) is >= -8 and <= -6;
            var version = azar.Elegir(PlanDelTurno.Versiones.Select(v => (v, p5 ? (v.Modelo == "Duster" ? v.Peso * 2.1 : v.Peso * 0.17) : v.Peso)).ToList());
            var prefijo = version.Prefijos[azar.Entero(0, version.Prefijos.Length - 1)];
            var lote = LoteSecuencial.Crear(dia, clave.Turno, prefijo, (numeros[prefijo]++).ToString(), version.Destino, version.Version, n);
            for (var k = 0; k < n; k++)
            {
                var x = ordenados[i + k];
                x.Version = version;
                x.Lote = lote;
                x.Posicion = k + 1;
                x.Modelo = version.Modelo;
                x.Color = azar.Elegir(Modelos.Colores(x.Modelo));
            }
            i += n;
        }
    }

    private Carro NuevoCarro(Plan x)
    {
        var alta = DateOnly.FromDateTime(cal.Instante(x.Alta).ToOffset(Calendario.Bogota).DateTime);
        var carro = new Carro(x.Secuencia.ToString(), Modelos.VinSintetico(x.Modelo, x.Secuencia), x.Modelo, x.Color, x.Secuencia, $"44{x.Secuencia:D6}", alta);
        carro.Programar(x.Lote, x.Posicion);
        return carro;
    }

    // Tarjetas del buzón: la que se libera vuelve al final de la fila y se reutiliza.
    private List<Tarjeta> AsignarTarjetas(List<Plan> enLinea)
    {
        var tarjetas = Enumerable.Range(1, 800).Select(n => new Tarjeta($"T-{n:D4}", null)).ToList();
        var buzon = new Queue<Tarjeta>(tarjetas);
        var eventos = enLinea.Select(x => (T: x.Alta, Libera: false, Plan: x))
            .Concat(enLinea.Where(x => x.Cert <= ahoraLab).Select(x => (T: x.Cert, Libera: true, Plan: x)))
            .OrderBy(e => e.T).ThenByDescending(e => e.Libera);
        var porNumero = tarjetas.ToDictionary(t => t.Numero);
        foreach (var (t, libera, x) in eventos)
        {
            var instante = cal.Instante(t);
            if (libera)
            {
                var tarjeta = porNumero[x.Tarjeta!];
                tarjeta.Liberar(instante);
                buzon.Enqueue(tarjeta);
            }
            else
            {
                var tarjeta = buzon.Dequeue();
                tarjeta.Asignar(x.Secuencia.ToString(), instante);
                x.Tarjeta = tarjeta.Numero;
            }
        }
        return tarjetas;
    }

    // ------------------------------------------------------------------ Recorrido por la línea

    private void ProgramarRecorrido(Plan x)
    {
        var orden = 0;
        void En(double t, Action<Carro> a) => x.Acciones.Add((t, orden++, a));
        DateTimeOffset I(double t) => cal.Instante(t);

        En(x.B[0], c => c.AsignarTarjeta(x.Tarjeta!, p.Preparador, I(x.B[0])));
        En(x.B[1], c => c.Escanear(p.Inspector[BaseLinea.Soldadura], I(x.B[1])));

        // Soldadura
        var midS = I((x.B[1] + x.B[2]) / 2);
        var dS = cal.DiaRelativo(midS, hoy);
        var nS = azar.Poisson(LambdaSoldadura);
        for (var i = 0; i < nS; i++) DefectoDeBase(x, BaseLinea.Soldadura, x.B[1], x.B[2], azar.Elegir(ProblemasSoldadura), azar.Elegir(Piezas), $"puesto {azar.Entero(1, 6)}", En);
        if (Calendario.TurnoDe(midS) == "B" && dS >= -2) // P1
            for (var i = azar.Poisson(LambdaSoldadura * .30 * 2); i > 0; i--)
                DefectoDeBase(x, BaseLinea.Soldadura, x.B[1], x.B[2], "proyección de soldadura", "LDER", "puesto 3", En);
        if (x.Version.Version == "4X4") // P7
            for (var i = azar.Poisson(0.06); i > 0; i--)
                DefectoDeBase(x, BaseLinea.Soldadura, x.B[1], x.B[2], "deformación de chapa", "TRA", $"puesto {azar.Entero(4, 6)}", En);
        En(x.B[2], c => c.DarVoBo(Recuadro.Soldadura, Resultado.Ok, null, null, p.Inspector[BaseLinea.Soldadura], I(x.B[2])));

        // Pintura: la tarjeta vuelve del stock y se confirma el chasís.
        En(x.B[3], c => c.ConfirmarChasis(p.Inspector[BaseLinea.Pintura], true, I(x.B[3])));
        var dP = cal.DiaRelativo(I((x.B[3] + x.B[4]) / 2), hoy);
        var nP = azar.Poisson(LambdaPintura);
        for (var i = 0; i < nP; i++) DefectoDeBase(x, BaseLinea.Pintura, x.B[3], x.B[4], azar.Elegir(ProblemasPintura), azar.Elegir(Piezas), $"cabina de pintura {azar.Entero(1, 3)}", En);
        if (dP >= -10) // P2
            for (var i = azar.Poisson(LambdaPintura * .35 * (Math.Pow(1.05, dP + 10) - 1)); i > 0; i--)
                DefectoDeBase(x, BaseLinea.Pintura, x.B[3], x.B[4], "depósito de partículas", "SUP", $"cabina de pintura {azar.Entero(1, 3)}", En);
        if (x.Modelo == "Kwid" && x.Lote.Destino == "MEX") // P6
            for (var i = azar.Poisson(0.08); i > 0; i--)
                DefectoDeBase(x, BaseLinea.Pintura, x.B[3], x.B[4], "rayón", azar.Probabilidad(.6) ? "PTI" : "PTD", $"cabina de pintura {azar.Entero(1, 3)}", En);
        En(x.B[4], c => c.DarVoBo(Recuadro.Pintura, Resultado.Ok, null, null, p.Inspector[BaseLinea.Pintura], I(x.B[4])));

        // Ensamble: por sistema. El Duster trae más ruidos (P5) y el Kwid, desde el día -5, otro perfil (P3).
        var nE = azar.Poisson(LambdaEnsamble);
        for (var i = 0; i < nE; i++) DefectoDeBase(x, BaseLinea.Ensamble, x.B[4], x.B[5], azar.Elegir(ProblemasEnsamble), null, $"puesto {azar.Entero(1, 7)}", En, azar.Elegir(SistemasEnsamble));
        if (x.Modelo == "Duster")
            for (var i = azar.Poisson(0.04); i > 0; i--) DefectoDeBase(x, BaseLinea.Ensamble, x.B[4], x.B[5], "ruido", null, $"puesto {azar.Entero(1, 7)}", En, "paneles y guarnecidos");
        if (x.Modelo == "Kwid" && cal.DiaRelativo(cal.Instante(x.Alta), hoy) >= -5)
            for (var i = azar.Poisson(0.03); i > 0; i--)
                DefectoDeBase(x, BaseLinea.Ensamble, x.B[4], x.B[5], azar.Probabilidad(.5) ? "falta la pieza" : "mal montado", null, $"puesto {azar.Entero(1, 7)}", En, azar.Elegir(SistemasEnsamble));
        En(x.B[4] + 60, c => c.DarVoBo(Recuadro.Motor, Resultado.Ok, null, $"M-{x.Secuencia % 100000:D5}", p.ControlDe[Recuadro.Motor], I(x.B[4] + 60)));
        En(x.B[4] + 90, c => c.DarVoBo(Recuadro.Llaves, Resultado.Ok, null, $"4F{x.Secuencia % 256:X2};4F{x.Secuencia % 256:X2}", p.ControlDe[Recuadro.Llaves], I(x.B[4] + 90)));
        En(x.B[5], c => c.DarVoBo(Recuadro.Ensamble, Resultado.Ok, null, null, p.Inspector[BaseLinea.Ensamble], I(x.B[5])));

        // Controles finales en serie. Un NOK deja un pendiente en MADC.
        string? anomalia = x.Nok is { } nok ? Anomalias[nok][azar.Entero(0, Anomalias[nok].Length - 1)] : null;
        for (var i = 0; i < Recuadros.ControlesFinales.Count; i++)
        {
            var r = Recuadros.ControlesFinales[i];
            var t = x.Controles[i];
            var esNok = r == x.Nok;
            var quien = p.ControlDe[r];
            En(t - 1, c => c.Escanear(quien, I(t - 1)));
            En(t, c => c.DarVoBo(r, esNok ? Resultado.Nok : Resultado.Ok, esNok ? anomalia : null, null, quien, I(t)));
        }

        // MADC: ficha del recuperador y validación del inspector; luego el Vo. Bo. de MADC.
        En(x.B[7], c => c.Escanear(p.Inspector[BaseLinea.Madc], I(x.B[7])));
        if (x.Nok is { } r2)
        {
            var sistema = Recuadros.SistemaParaNok(r2, anomalia!);
            var tFicha = x.B[7] + azar.Uniforme(5, Math.Max(6, (x.B[8] - x.B[7]) / 2));
            var tValida = Math.Min(tFicha + azar.LogNormal(2, 15), x.B[8] - 2);
            En(tFicha, c => c.RegistrarFicha(sistema, new ChequeoFicha(true, true, true), [azar.Probabilidad(.5) ? "conector" : "tornillería"], p.Recuperador["R-M"], I(tFicha)));
            En(tValida, c =>
            {
                foreach (var d in c.Defectos.Where(d => d.Estado == EstadoDefecto.Recuperado && d.Base == BaseLinea.Madc).ToList())
                    c.ValidarDefecto(d.Id, p.Inspector[BaseLinea.Madc], I(tValida));
            });
        }
        En(x.B[8], c => c.DarVoBo(Recuadro.Madc, Resultado.Ok, null, null, p.Inspector[BaseLinea.Madc], I(x.B[8])));
        En(x.B[9] - 2, c => c.Escanear(p.Pagador, I(x.B[9] - 2)));
        En(x.B[9], c => c.Certificar(p.Pagador, Reglas.ChequeoAntesDeEntregar.ToArray(), I(x.B[9])));
    }

    // Un defecto de base: lo registra el inspector (o lo reporta un operario y el inspector lo confirma),
    // el recuperador escanea y sella, y el inspector valida. Todo antes del Vo. Bo. de la base.
    private void DefectoDeBase(Plan x, BaseLinea base_, double desde, double hasta, string problema, string? pieza, string puesto,
        Action<double, Action<Carro>> en, string? sistema = null)
    {
        if (hasta - desde < 30) return;
        var limite = hasta - 3;
        var tRegistro = azar.Uniforme(desde + 5, Math.Max(desde + 6, hasta - 50));
        var porOperario = azar.Probabilidad(.3);
        var tPendiente = porOperario ? Math.Min(tRegistro + azar.LogNormal(2, 10), limite - 8) : tRegistro;
        var tRecupera = Math.Min(tPendiente + azar.LogNormal(5, 40), limite - 4);
        var tValida = Math.Min(tRecupera + azar.LogNormal(2, 15), limite - 1);
        if (tRecupera <= tPendiente + 1 || tValida <= tRecupera) { tRecupera = tPendiente + 1; tValida = tRecupera + 1; }

        var recuperador = base_ switch
        {
            BaseLinea.Soldadura => azar.Probabilidad(.5) ? p.Recuperador["R-S1"] : p.Recuperador["R-S2"],
            BaseLinea.Pintura => p.Recuperador["R-P1"],
            _ => p.Recuperador["R-E3"],
        };

        // P4: en los días -20 a -18, R-S2 sella al final del turno todo lo que tiene pendiente.
        if (base_ == BaseLinea.Soldadura && FinDeTurnoEnLote(desde, hasta, tPendiente) is { } fin)
        {
            recuperador = p.Recuperador["R-S2"];
            tRecupera = fin - azar.Uniforme(1, 9);
            tValida = Math.Min(tRecupera + azar.Uniforme(2, 6), limite - 1);
        }

        var inspector = p.Inspector[base_];
        var operario = p.Operario(base_, puesto, azar);
        var celda = pieza is null ? null : $"{azar.Entero(1, 4)}{"ABCDEFGH"[azar.Entero(0, azar.Probabilidad(.9) ? 5 : 7)]}";
        var ubicacion = pieza is null ? Ubicacion.EnSistema(sistema!) : Ubicacion.EnPieza(pieza, celda);
        var id = Guid.CreateVersion7(cal.Instante(tRegistro));
        var rechazo = azar.Probabilidad(.04) && limite - tValida > 20;

        en(tRegistro, c => c.RegistrarDefecto(id, base_, ubicacion, problema, porOperario ? operario : inspector, cal.Instante(tRegistro), puesto));
        if (porOperario)
        {
            var llamado = Llamado.Crear(Guid.CreateVersion7(cal.Instante(tRegistro)), operario, x.Secuencia.ToString(), $"{problema} · {ubicacion}", cal.Instante(tRegistro));
            if (tPendiente <= ahoraLab) llamado.Atender(inspector, cal.Instante(tPendiente));
            if (tRegistro <= ahoraLab) llamados.Add(llamado);
            en(tPendiente, c => c.ConfirmarReporte(id, inspector, cal.Instante(tPendiente)));
        }
        else if (problema is "otro: avisar al supervisor" or "la pieza llegó dañada" && tRegistro <= ahoraLab)
        {
            var llamado = Llamado.Crear(Guid.CreateVersion7(cal.Instante(tRegistro)), inspector, x.Secuencia.ToString(), $"{problema} · {ubicacion}", cal.Instante(tRegistro));
            var tAtiende = tRegistro + azar.LogNormal(2, 12);
            if (tAtiende <= ahoraLab) llamado.Atender(p.Supervisor, cal.Instante(tAtiende));
            llamados.Add(llamado);
        }
        // El escaneo va unos segundos reales antes del sello: restar minutos laborales a las 5:00 caería la noche anterior.
        en(tRecupera - 0.01, c => c.Escanear(recuperador, cal.Instante(tRecupera).AddSeconds(-90)));
        en(tRecupera, c => c.RecuperarDefecto(id, recuperador, cal.Instante(tRecupera)));
        if (rechazo)
        {
            var tRe = tValida + azar.Uniforme(4, 10);
            var tVal2 = tRe + azar.Uniforme(2, 6);
            en(tValida, c => c.RechazarDefecto(id, inspector, "quedó igual", cal.Instante(tValida)));
            en(tRe - 0.01, c => c.Escanear(recuperador, cal.Instante(tRe).AddSeconds(-90)));
            en(tRe, c => c.RecuperarDefecto(id, recuperador, cal.Instante(tRe)));
            en(tVal2, c => c.ValidarDefecto(id, inspector, cal.Instante(tVal2)));
        }
        else en(tValida, c => c.ValidarDefecto(id, inspector, cal.Instante(tValida)));
    }

    // Fin de turno (13:55 o 22:50) dentro de la ventana de Soldadura en los días del patrón P4.
    private double? FinDeTurnoEnLote(double desde, double hasta, double tPendiente)
    {
        foreach (var hora in new[] { new TimeOnly(13, 55), new TimeOnly(22, 50) })
        {
            var diaInicio = DateOnly.FromDateTime(cal.Instante(desde).ToOffset(Calendario.Bogota).DateTime);
            foreach (var dia in new[] { diaInicio, diaInicio.AddDays(1) })
            {
                var fin = cal.Laboral(new DateTimeOffset(dia.ToDateTime(hora), Calendario.Bogota));
                var d = cal.DiaRelativo(cal.Instante(fin - 1), hoy);
                if (d is >= -20 and <= -18 && fin > desde && fin < hasta - 8 && tPendiente < fin - 6) return fin;
            }
        }
        return null;
    }

    // Llamados al supervisor que no vienen de un reporte: de 3 a 6 por turno.
    private void GenerarLlamadosDeTurno()
    {
        (BaseLinea, double)[] bases = [(BaseLinea.Soldadura, .4), (BaseLinea.Pintura, .25), (BaseLinea.Ensamble, .25), (BaseLinea.ControlesFinales, .1)];
        string[] textos = ["falta material en el puesto", "herramienta con falla", "otro: avisar al supervisor", "duda con la secuencia"];
        var indiceHoy = cal.DiasHabiles.ToList().FindIndex(d => d >= hoy);
        foreach (var dia in cal.DiasHabiles.Skip(Math.Max(0, indiceHoy - dias)).Take(dias + 1))
        {
            foreach (var (inicio, fin) in new[] { (new TimeOnly(5, 0), new TimeOnly(13, 55)), (new TimeOnly(13, 55), new TimeOnly(22, 50)) })
            {
                var desde = cal.Laboral(new DateTimeOffset(dia.ToDateTime(inicio), Calendario.Bogota));
                var hasta = cal.Laboral(new DateTimeOffset(dia.ToDateTime(fin), Calendario.Bogota));
                for (var i = azar.Entero(3, 6); i > 0; i--)
                {
                    var t = azar.Uniforme(desde + 5, hasta - 5);
                    if (t > ahoraLab) continue;
                    var b = azar.Elegir(bases);
                    var quien = b == BaseLinea.ControlesFinales
                        ? p.ControlDe[Recuadros.ControlesFinales[azar.Entero(0, Recuadros.ControlesFinales.Count - 1)]]
                        : p.Operario(b, $"puesto {azar.Entero(1, 6)}", azar);
                    var llamado = Llamado.Crear(Guid.CreateVersion7(cal.Instante(t)), quien, null, textos[azar.Entero(0, textos.Length - 1)], cal.Instante(t));
                    var tAtiende = t + azar.LogNormal(2, 12);
                    if (tAtiende <= ahoraLab) llamado.Atender(p.Supervisor, cal.Instante(tAtiende));
                    llamados.Add(llamado);
                }
            }
        }
    }

    // ------------------------------------------------------------------ Guardar

    private static async Task GuardarAsync(ContextoEtiqueta db, List<Carro> carros, List<Tarjeta> tarjetas, List<Llamado> llamados)
    {
        Console.WriteLine("Borrando la historia anterior…");
        await db.Eventos.ExecuteDeleteAsync();
        await db.Llamados.ExecuteDeleteAsync();
        await db.Carros.ExecuteDeleteAsync();
        await db.Tarjetas.ExecuteDeleteAsync();

        db.ChangeTracker.AutoDetectChangesEnabled = false;
        var lote = 0;
        foreach (var grupo in carros.Chunk(400))
        {
            db.Carros.AddRange(grupo);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            if (++lote % 10 == 0) Console.WriteLine($"  {Math.Min(lote * 400, carros.Count)} de {carros.Count} carros guardados");
        }
        db.Tarjetas.AddRange(tarjetas);
        db.Llamados.AddRange(llamados);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.ChangeTracker.AutoDetectChangesEnabled = true;
        Console.WriteLine("Historia guardada.");
    }

    // ------------------------------------------------------------------ Personal

    private sealed class Personal
    {
        public required Usuario Preparador, Pagador, Supervisor;
        public required Dictionary<BaseLinea, Usuario> Inspector;
        // Quién firma cada recuadro de controles: la persona de ese puesto.
        public required Dictionary<Recuadro, Usuario> ControlDe;
        public required Dictionary<string, Usuario> Recuperador;
        private readonly Dictionary<(BaseLinea, string), Usuario> operarios = [];

        // Operarios ficticios por base y puesto, con identificador estable. No son cuentas de la app.
        public Usuario Operario(BaseLinea b, string puesto, Azar azar)
        {
            if (operarios.TryGetValue((b, puesto), out var o)) return o;
            var nombre = NombresOperarios[operarios.Count % NombresOperarios.Length];
            var id = new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"operario|{b}|{puesto}")));
            o = new Usuario(id, nombre, string.Concat(nombre.Where(char.IsUpper)), Rol.Operario, b, puesto);
            operarios[(b, puesto)] = o;
            return o;
        }

        public static async Task<Personal> CargarAsync(UserManager<UsuarioPlanta> usuarios)
        {
            async Task<Usuario> U(string nombre) =>
                (await usuarios.FindByNameAsync(nombre) ?? throw new InvalidOperationException($"Falta el usuario {nombre}: corra antes el sembrador de usuarios.")).ADominio();
            return new Personal
            {
                Preparador = await U("atorres"), Pagador = await U("svelez"), Supervisor = await U("supervision.turno"),
                ControlDe = new()
                {
                    [Recuadro.Motor] = await U("jvargas"), [Recuadro.Llaves] = await U("jvargas"), [Recuadro.Pev] = await U("sruiz"),
                    [Recuadro.Alineacion] = await U("ocardona"), [Recuadro.Rodaje] = await U("hrestrepo"), [Recuadro.Pista] = await U("mibanez"),
                    [Recuadro.Guaje] = await U("fpatino"), [Recuadro.Pesd] = await U("yosorio"), [Recuadro.Vigilancia] = await U("kmontoya"),
                },
                Inspector = new()
                {
                    [BaseLinea.Soldadura] = await U("mcastro"), [BaseLinea.Pintura] = await U("etorres"),
                    [BaseLinea.Ensamble] = await U("lmunoz"), [BaseLinea.Madc] = await U("parango"),
                },
                Recuperador = new()
                {
                    ["R-S1"] = await U("rgomez"), ["R-S2"] = await U("nzapata"), ["R-P1"] = await U("cguiza"),
                    ["R-E3"] = await U("apena"), ["R-M"] = await U("lrios"),
                },
            };
        }
    }
}
