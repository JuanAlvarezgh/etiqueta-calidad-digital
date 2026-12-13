using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Etiqueta.Dominio;
using Etiqueta.Infraestructura;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Sembrador;

// Prueba en vivo con visitantes. Deja listas:
//  - cuentas de operario de Soldadura con usuario y clave cortos (op1, op2…) y sin cambio de clave obligatorio,
//    para que entren en segundos desde su propio celular;
//  - las tarjetas físicas colgadas en los primeros carros del secuencial del día, como si base rodante las
//    hubiera leído a la hora indicada (con su Vo. Bo. de SANOP y su registro en la actividad).
// Las cuentas son desechables: después de la prueba se desactivan desde Administración.
public static class Invitados
{
    public static async Task PrepararAsync(ContextoEtiqueta db, UserManager<UsuarioPlanta> usuarios, DateOnly fecha,
        DateTimeOffset hora, int cantidad, bool liberarOcupadas, string rutaLista, int semilla)
    {
        if (!await db.Carros.AnyAsync(c => c.FechaProgramada == fecha))
            await PlanDelTurno.SembrarSecuenciaAsync(db, fecha, semilla);
        else
            Console.WriteLine($"Ya hay secuencial cargado para el {fecha:yyyy-MM-dd}.");

        var cuentas = await CuentasAsync(usuarios, cantidad);
        var tarjetas = await TarjetasAsync(db, usuarios, fecha, hora, liberarOcupadas);
        await CerrarLlamadosViejosAsync(db, usuarios, hora);
        EscribirLista(rutaLista, fecha, cuentas, tarjetas);
        Console.WriteLine($"Lista para imprimir en {rutaLista}");
    }

    private static async Task<List<(string Usuario, string Clave)>> CuentasAsync(UserManager<UsuarioPlanta> usuarios, int cantidad)
    {
        var lista = new List<(string, string)>();
        var usadas = new HashSet<string>();
        for (var i = 1; i <= cantidad; i++)
        {
            var usuario = $"op{i}";
            string clave;
            do clave = RandomNumberGenerator.GetInt32(1000, 10000).ToString(); while (!usadas.Add(clave));

            var cuenta = await usuarios.FindByNameAsync(usuario);
            var nueva = cuenta is null;
            cuenta ??= new UsuarioPlanta { Id = Guid.CreateVersion7(), UserName = usuario, LockoutEnabled = true };
            cuenta.Nombre = $"Invitado {i}";
            cuenta.Iniciales = $"I{i}";
            cuenta.Rol = Rol.Operario;
            cuenta.Base = BaseLinea.Soldadura;
            cuenta.Puesto = "puesto 3";
            cuenta.Activo = true;
            cuenta.DebeCambiarClave = false;
            cuenta.LockoutEnd = null;
            cuenta.AccessFailedCount = 0;
            // Clave corta a propósito: se guarda con el mismo cifrado de Identity, sin pasar por la regla de 10 caracteres.
            cuenta.PasswordHash = usuarios.PasswordHasher.HashPassword(cuenta, clave);
            cuenta.SecurityStamp = Guid.NewGuid().ToString("N");
            Exigir(nueva ? await usuarios.CreateAsync(cuenta) : await usuarios.UpdateAsync(cuenta), usuario);
            lista.Add((usuario, clave));
        }
        Console.WriteLine($"{cantidad} cuentas de invitado listas (op1 a op{cantidad}).");
        return lista;
    }

    private static async Task<List<(string Tarjeta, string? Cabina, string Nota)>> TarjetasAsync(ContextoEtiqueta db,
        UserManager<UsuarioPlanta> usuarios, DateOnly fecha, DateTimeOffset hora, bool liberarOcupadas)
    {
        var preparador = (await usuarios.Users.FirstOrDefaultAsync(u => u.Rol == Rol.Preparador && u.Activo))
            ?? throw new InvalidOperationException("No hay una cuenta de base rodante activa.");
        var quien = preparador.ADominio();
        var resultado = new List<(string, string?, string)>();

        await PlanDelTurno.SembrarTarjetasFisicasAsync(db);
        foreach (var numero in PlanDelTurno.TarjetasFisicas)
        {
            var t = await db.Tarjetas.FirstAsync(x => x.Numero == numero);
            if (t.Estado == EstadoTarjeta.Asignada)
            {
                var anterior = await db.Carros.FirstOrDefaultAsync(c => c.Cabina == t.CabinaActual);
                if (anterior?.FechaProgramada == fecha && anterior.Certificacion is null)
                {
                    resultado.Add((numero, anterior.Cabina, "ya estaba lista"));
                    continue;
                }
                if (!liberarOcupadas)
                {
                    resultado.Add((numero, null, $"ocupada en la cabina {t.CabinaActual}: no se tocó"));
                    continue;
                }
                // Carro de una prueba anterior que nunca se certificó: se le quita la tarjeta para reutilizarla.
                t.Liberar(hora);
                if (anterior is not null && anterior.TarjetaActual == numero)
                    db.Entry(anterior).Property(c => c.TarjetaActual).CurrentValue = null;
                await db.SaveChangesAsync();
            }
            else if (t.Estado != EstadoTarjeta.Libre)
            {
                resultado.Add((numero, null, $"marcada como {t.Estado.ToString().ToLowerInvariant()}: no se tocó"));
                continue;
            }

            var carro = await db.Carros
                .Where(c => c.FechaProgramada == fecha && c.TarjetaActual == null && c.Certificacion == null
                    && c.Ubicacion == UbicacionCarro.BaseRodante && !c.VoBos.Any(v => v.Recuadro == Recuadro.Sanop))
                .OrderBy(c => c.Secuencia).FirstOrDefaultAsync()
                ?? throw new InvalidOperationException($"No quedan carros por asignar en el secuencial del {fecha:yyyy-MM-dd}.");
            carro.AsignarTarjeta(numero, quien, hora);
            t.Asignar(carro.Cabina, hora);
            db.Eventos.Add(new Evento
            {
                Id = Guid.CreateVersion7(),
                Tipo = "asignacion",
                Cabina = carro.Cabina,
                UsuarioId = preparador.Id,
                NombreUsuario = preparador.Nombre,
                Rol = preparador.Rol.ToString(),
                Turno = Turnos.En(hora)?.Id,
                HoraServidor = hora,
                Datos = JsonSerializer.Serialize(new { tarjeta = numero, manual = false }),
            });
            await db.SaveChangesAsync();
            resultado.Add((numero, carro.Cabina, $"{carro.Modelo} · {carro.Color}"));
        }
        foreach (var (tarjeta, cabina, nota) in resultado)
            Console.WriteLine($"  {tarjeta} → {cabina ?? "—"} ({nota})");
        return resultado;
    }

    // Los llamados que quedaron abiertos de la historia de prueba se atienden a nombre de supervisión: así, en la
    // prueba, la banda roja del inspector y del supervisor solo muestra los llamados de los invitados.
    private static async Task CerrarLlamadosViejosAsync(ContextoEtiqueta db, UserManager<UsuarioPlanta> usuarios, DateTimeOffset hora)
    {
        var supervisor = await usuarios.Users.FirstOrDefaultAsync(u => u.Rol == Rol.Supervisor && u.Activo);
        if (supervisor is null) return;
        var abiertos = await db.Llamados.Where(l => l.Estado == EstadoLlamado.Abierto && l.Hora < hora).ToListAsync();
        foreach (var l in abiertos) l.Atender(supervisor.ADominio(), hora);
        await db.SaveChangesAsync();
        Console.WriteLine($"{abiertos.Count} llamados viejos atendidos por {supervisor.Nombre}.");
    }

    private static void EscribirLista(string ruta, DateOnly fecha, List<(string Usuario, string Clave)> cuentas,
        List<(string Tarjeta, string? Cabina, string Nota)> tarjetas)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Prueba en vivo · {fecha:dd/MM/yyyy}");
        sb.AppendLine();
        sb.AppendLine("Cuentas de invitado (operario de Soldadura, puesto 3). Entrar en etiqueta.example.com. No se versiona.");
        sb.AppendLine();
        sb.AppendLine("| usuario | clave |");
        sb.AppendLine("|---|---|");
        foreach (var (u, c) in cuentas) sb.AppendLine($"| {u} | {c} |");
        sb.AppendLine();
        sb.AppendLine("| tarjeta | cabina | nota |");
        sb.AppendLine("|---|---|---|");
        foreach (var (t, cab, n) in tarjetas) sb.AppendLine($"| {t} | {cab ?? "—"} | {n} |");
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
    }

    private static void Exigir(IdentityResult r, string usuario)
    {
        if (!r.Succeeded) throw new InvalidOperationException($"{usuario}: {string.Join("; ", r.Errors.Select(e => e.Description))}");
    }
}
