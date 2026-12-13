using Etiqueta.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Etiqueta.Infraestructura;

// Mapeo del dominio a PostgreSQL. Cada colección del carro va en su propia tabla con columnas legibles:
// el tablero las consulta directo y TI de la planta las puede leer sin conocer el código.

internal sealed class ConfigCarro : IEntityTypeConfiguration<Carro>
{
    public void Configure(EntityTypeBuilder<Carro> c)
    {
        c.ToTable("carros");
        c.HasKey(x => x.Cabina);
        c.Property(x => x.Cabina).HasMaxLength(12);
        c.Property(x => x.Vin).HasMaxLength(17);
        c.Property(x => x.Modelo).HasMaxLength(30);
        c.Property(x => x.Color).HasMaxLength(30);
        c.Property(x => x.OrdenFabricacion).HasMaxLength(20);
        c.Property(x => x.Motor).HasMaxLength(30);
        c.Property(x => x.TurnoProgramado).HasMaxLength(1);
        c.Property(x => x.Prefijo).HasMaxLength(6);
        c.Property(x => x.Lote).HasMaxLength(10);
        c.Property(x => x.Destino).HasMaxLength(6);
        c.Property(x => x.VersionComercial).HasMaxLength(30);
        c.Property(x => x.TarjetaActual).HasMaxLength(6);
        c.Property(x => x.Huella).HasMaxLength(64).IsFixedLength();
        c.Property(x => x.Ubicacion).HasConversion<string>().HasMaxLength(20);
        c.Property(x => x.Version).IsRowVersion();
        c.Ignore(x => x.BaseActual);

        c.HasIndex(x => x.Vin).IsUnique();
        c.HasIndex(x => x.OrdenFabricacion);
        c.HasIndex(x => x.Secuencia).IsUnique();
        c.HasIndex(x => x.Ubicacion);
        // El secuencial de un día, en orden; y cada carro de un lote una sola vez por fecha.
        c.HasIndex(x => new { x.FechaProgramada, x.Secuencia });
        c.HasIndex(x => new { x.FechaProgramada, x.Prefijo, x.Lote, x.PosicionLote }).IsUnique().HasFilter("fecha_programada IS NOT NULL");
        c.HasIndex(x => new { x.VersionComercial, x.Destino });
        // Un carro con una sola tarjeta activa, y una tarjeta en un solo carro.
        c.HasIndex(x => x.TarjetaActual).IsUnique().HasFilter("tarjeta_actual IS NOT NULL");

        c.OwnsOne(x => x.Certificacion, o =>
        {
            o.Property(p => p.UsuarioId).HasColumnName("certificado_por");
            o.Property(p => p.NombreUsuario).HasColumnName("certificado_nombre").HasMaxLength(120);
            o.Property(p => p.Hora).HasColumnName("certificado_en");
        });

        c.HasMany(x => x.Defectos).WithOne().HasForeignKey("cabina").IsRequired().OnDelete(DeleteBehavior.Cascade);

        c.OwnsMany(x => x.VoBos, v =>
        {
            v.ToTable("vobos");
            v.WithOwner().HasForeignKey("cabina");
            v.Property<long>("id").UseIdentityAlwaysColumn();
            v.HasKey("id");
            v.Property(p => p.Recuadro).HasConversion<string>().HasMaxLength(20);
            v.Property(p => p.Resultado).HasConversion<string>().HasMaxLength(3);
            v.Property(p => p.Detalle).HasMaxLength(200);
            v.Property(p => p.NombreUsuario).HasMaxLength(120);
            v.HasIndex("cabina", nameof(VoBo.Recuadro));
        });

        c.OwnsMany(x => x.Escaneos, e =>
        {
            e.ToTable("escaneos");
            e.WithOwner().HasForeignKey("cabina");
            e.Property<long>("id").UseIdentityAlwaysColumn();
            e.HasKey("id");
            e.HasIndex("cabina", nameof(Escaneo.Hora));
        });

        c.OwnsMany(x => x.Ficha, f =>
        {
            f.ToTable("ficha_madc");
            f.WithOwner().HasForeignKey("cabina");
            f.Property<long>("id").UseIdentityAlwaysColumn();
            f.HasKey("id");
            f.Property(p => p.Sistema).HasMaxLength(60);
            f.Property(p => p.Sello).HasMaxLength(30);
        });
    }
}

internal sealed class ConfigDefecto : IEntityTypeConfiguration<Defecto>
{
    public void Configure(EntityTypeBuilder<Defecto> d)
    {
        d.ToTable("defectos");
        d.HasKey(x => x.Id);
        d.Property(x => x.Id).ValueGeneratedNever();
        d.Property(x => x.Base).HasConversion<string>().HasMaxLength(20);
        d.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
        d.Property(x => x.Problema).HasMaxLength(Defecto.LargoProblema);
        d.Property(x => x.PuestoOrigen).HasMaxLength(Defecto.LargoPuestoOrigen);
        d.Property(x => x.Descripcion).HasMaxLength(Defecto.LargoDescripcion);
        d.Property(x => x.SelloRecuperacion).HasMaxLength(30);
        d.Property(x => x.SelloValidacion).HasMaxLength(10);
        d.Ignore(x => x.EstaAbierto);

        d.OwnsOne(x => x.Ubicacion, u =>
        {
            u.Property(p => p.Pieza).HasColumnName("pieza").HasMaxLength(10);
            u.Property(p => p.Celda).HasColumnName("celda").HasMaxLength(4);
            u.Property(p => p.Sistema).HasColumnName("sistema").HasMaxLength(60);
        });
        d.Navigation(x => x.Ubicacion).IsRequired();

        d.OwnsMany(x => x.Historial, m =>
        {
            m.ToTable("movimientos");
            m.WithOwner().HasForeignKey("defecto_id");
            m.Property<long>("id").UseIdentityAlwaysColumn();
            m.HasKey("id");
            m.Property(p => p.Accion).HasConversion<string>().HasMaxLength(20);
            m.Property(p => p.NombreUsuario).HasMaxLength(120);
            m.Property(p => p.Sello).HasMaxLength(30);
            m.Property(p => p.Detalle).HasMaxLength(200);
            m.HasIndex(nameof(Movimiento.Hora));
        });

        d.HasIndex(x => new { x.Base, x.Estado });
        d.HasIndex(x => x.CreadoEn);
    }
}

internal sealed class ConfigTarjeta : IEntityTypeConfiguration<Tarjeta>
{
    public void Configure(EntityTypeBuilder<Tarjeta> t)
    {
        t.ToTable("tarjetas");
        t.HasKey(x => x.Numero);
        t.Property(x => x.Numero).HasMaxLength(6);
        t.Property(x => x.UidNfc).HasMaxLength(20);
        t.Property(x => x.Estado).HasConversion<string>().HasMaxLength(10);
        t.Property(x => x.CabinaActual).HasMaxLength(12);
        t.Property(x => x.Version).IsRowVersion();
        t.HasIndex(x => x.UidNfc).IsUnique().HasFilter("uid_nfc IS NOT NULL");
        t.HasIndex(x => x.CabinaActual).IsUnique().HasFilter("cabina_actual IS NOT NULL");
        t.HasIndex(x => x.Estado);

        t.OwnsMany(x => x.Asignaciones, a =>
        {
            a.ToTable("asignaciones_tarjeta");
            a.WithOwner().HasForeignKey("tarjeta");
            a.Property<long>("id").UseIdentityAlwaysColumn();
            a.HasKey("id");
            a.Property(p => p.Cabina).HasMaxLength(12);
            a.HasIndex(nameof(AsignacionTarjeta.Cabina));
        });
    }
}

internal sealed class ConfigLlamado : IEntityTypeConfiguration<Llamado>
{
    public void Configure(EntityTypeBuilder<Llamado> l)
    {
        l.ToTable("llamados");
        l.HasKey(x => x.Id);
        l.Property(x => x.Id).ValueGeneratedNever();
        l.Property(x => x.Base).HasConversion<string>().HasMaxLength(20);
        l.Property(x => x.Estado).HasConversion<string>().HasMaxLength(10);
        l.Property(x => x.Puesto).HasMaxLength(30);
        l.Property(x => x.Cabina).HasMaxLength(12);
        l.Property(x => x.Texto).HasMaxLength(300);
        l.Property(x => x.NombreCreador).HasMaxLength(120);
        l.Property(x => x.NombreAtendio).HasMaxLength(120);
        // Dos personas que atienden a la vez: gana la primera; la segunda recibe «ya lo atendió…».
        l.Property(x => x.Version).IsRowVersion();
        l.Ignore(x => x.MinutosDeEspera);
        l.HasIndex(x => new { x.Estado, x.Base });
        l.HasIndex(x => x.Hora);
    }
}

internal sealed class ConfigEvento : IEntityTypeConfiguration<Evento>
{
    public void Configure(EntityTypeBuilder<Evento> e)
    {
        e.ToTable("eventos");
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).ValueGeneratedNever();
        e.Property(x => x.Tipo).HasMaxLength(40);
        e.Property(x => x.Cabina).HasMaxLength(12);
        e.Property(x => x.NombreUsuario).HasMaxLength(120);
        e.Property(x => x.Rol).HasMaxLength(20);
        e.Property(x => x.Turno).HasMaxLength(5);
        e.Property(x => x.Dispositivo).HasMaxLength(60);
        e.Property(x => x.Aparato).HasMaxLength(40);
        e.Property(x => x.Datos).HasColumnType("jsonb");
        e.HasIndex(x => x.Cabina);
        e.HasIndex(x => x.HoraServidor);
        e.HasIndex(x => x.Tipo);
    }
}
