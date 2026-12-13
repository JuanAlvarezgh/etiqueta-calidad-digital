using Etiqueta.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Etiqueta.Infraestructura;

// Por qué terminó una sesión antes de vencer. Las que vencen al cambiar de turno quedan sin motivo.
public enum CierreSesion { Salio, Revocada, CuentaDesactivada, ClaveRestablecida }

// Cada ingreso al turno. La cookie lleva su id y cada petición confirma que siga abierta:
// así administración puede cerrar la sesión de un celular perdido sin esperar al cambio de turno.
public sealed class SesionPlanta
{
    public Guid Id { get; init; }
    public Guid UsuarioId { get; init; }
    public string Dispositivo { get; init; } = "";
    // Tipo de aparato según el navegador («app Android», «Edge · Windows»), para reconocerlo sin el identificador.
    public string? Aparato { get; init; }
    public string? Ip { get; init; }
    public DateTimeOffset Inicio { get; init; }
    public DateTimeOffset Vence { get; init; }
    public DateTimeOffset? CerradaEn { get; set; }
    public CierreSesion? Cierre { get; set; }
    public Guid? CerradaPor { get; set; }
    public string? NombreCerro { get; set; }

    public bool AbiertaEn(DateTimeOffset ahora) => CerradaEn is null && Vence > ahora;
}

// Un valor de una lista que administra calidad. El texto en español es lo que queda en la historia
// del carro: no se edita. Para cambiarlo se desactiva y se crea otro; las traducciones sí se editan.
public sealed class ValorCatalogo
{
    public Guid Id { get; init; }
    public ListaCatalogo Lista { get; init; }
    public string Texto { get; init; } = "";
    public string? Pt { get; set; }
    public string? En { get; set; }
    public string? Ko { get; set; }
    public string? Fr { get; set; }
    public int Orden { get; set; }
    public bool Activo { get; set; } = true;
    public uint Version { get; private set; }
}

internal sealed class ConfigSesion : IEntityTypeConfiguration<SesionPlanta>
{
    public void Configure(EntityTypeBuilder<SesionPlanta> s)
    {
        s.ToTable("sesiones");
        s.HasKey(x => x.Id);
        s.Property(x => x.Dispositivo).HasMaxLength(60);
        s.Property(x => x.Aparato).HasMaxLength(40);
        s.Property(x => x.Ip).HasMaxLength(45);
        s.Property(x => x.Cierre).HasConversion<string>().HasMaxLength(20);
        s.Property(x => x.NombreCerro).HasMaxLength(120);
        s.HasIndex(x => x.UsuarioId);
        s.HasIndex(x => x.Vence).HasFilter("cerrada_en IS NULL");
        s.HasOne<UsuarioPlanta>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ConfigValorCatalogo : IEntityTypeConfiguration<ValorCatalogo>
{
    public void Configure(EntityTypeBuilder<ValorCatalogo> v)
    {
        v.ToTable("catalogos");
        v.HasKey(x => x.Id);
        v.Property(x => x.Lista).HasConversion<string>().HasMaxLength(30);
        v.Property(x => x.Texto).HasMaxLength(120);
        v.Property(x => x.Pt).HasMaxLength(160);
        v.Property(x => x.En).HasMaxLength(160);
        v.Property(x => x.Ko).HasMaxLength(160);
        v.Property(x => x.Fr).HasMaxLength(160);
        v.Property(x => x.Version).IsRowVersion();
        v.HasIndex(x => new { x.Lista, x.Texto }).IsUnique();
    }
}
