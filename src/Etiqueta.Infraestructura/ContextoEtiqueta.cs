using Etiqueta.Dominio;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Infraestructura;

public sealed class ContextoEtiqueta(DbContextOptions<ContextoEtiqueta> opciones)
    : IdentityDbContext<UsuarioPlanta, IdentityRole<Guid>, Guid>(opciones), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Carro> Carros => Set<Carro>();
    public DbSet<Defecto> Defectos => Set<Defecto>();
    public DbSet<Tarjeta> Tarjetas => Set<Tarjeta>();
    public DbSet<Llamado> Llamados => Set<Llamado>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<SesionPlanta> Sesiones => Set<SesionPlanta>();
    public DbSet<ValorCatalogo> ValoresCatalogo => Set<ValorCatalogo>();

    // El carro completo (defectos con su historial, Vo. Bo., escaneos y ficha) para aplicarle una regla.
    public Task<Carro?> CarroCompletoAsync(string cabina, CancellationToken cancelar = default) =>
        Carros.Include(c => c.Defectos).FirstOrDefaultAsync(c => c.Cabina == cabina, cancelar);

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);

        modelo.Entity<DataProtectionKey>().ToTable("claves_proteccion_datos");
        modelo.Entity<IdentityRole<Guid>>().ToTable("roles");
        modelo.Entity<IdentityUserRole<Guid>>().ToTable("usuarios_roles");
        modelo.Entity<IdentityUserClaim<Guid>>().ToTable("usuarios_reclamos");
        modelo.Entity<IdentityRoleClaim<Guid>>().ToTable("roles_reclamos");
        modelo.Entity<IdentityUserLogin<Guid>>().ToTable("usuarios_ingresos_externos");
        modelo.Entity<IdentityUserToken<Guid>>().ToTable("usuarios_tokens");

        modelo.Entity<UsuarioPlanta>(u =>
        {
            u.ToTable("usuarios");
            u.Property(x => x.Nombre).HasMaxLength(120).IsRequired();
            u.Property(x => x.Iniciales).HasMaxLength(4).IsRequired();
            u.Property(x => x.Rol).HasConversion<string>().HasMaxLength(20);
            u.Property(x => x.Base).HasConversion<string>().HasMaxLength(20);
            u.Property(x => x.Puesto).HasMaxLength(30);
            u.Property(x => x.Idioma).HasMaxLength(5);
        });

        modelo.ApplyConfigurationsFromAssembly(typeof(ContextoEtiqueta).Assembly);
    }

    // PostgreSQL guarda instantes en UTC. Toda hora se convierte al guardar, venga del servidor
    // o del dispositivo con su zona (-05:00 en Bogotá); al leer, la interfaz la muestra en hora de planta.
    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<DateTimeOffset>().HaveConversion<AUtc>();
    }

    private sealed class AUtc() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, DateTimeOffset>(
        v => v.ToUniversalTime(), v => v);

    public override int SaveChanges(bool aceptar)
    {
        ValidadorDeTextos.Validar(ChangeTracker);
        TocarCarros();
        return base.SaveChanges(aceptar);
    }

    public override Task<int> SaveChangesAsync(bool aceptar, CancellationToken cancelar = default)
    {
        ValidadorDeTextos.Validar(ChangeTracker);
        TocarCarros();
        return base.SaveChangesAsync(aceptar, cancelar);
    }

    // Concurrencia por agregado: si cambió algo adentro del carro (un defecto, un Vo. Bo., un escaneo),
    // se actualiza también la fila del carro. Así su xmin se compara y, si otra persona lo cambió
    // al mismo tiempo, la segunda recibe un conflicto en lugar de pisar el trabajo de la primera.
    private void TocarCarros()
    {
        var cambioAdentro = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            e.Entity is Defecto or VoBo or Escaneo or RegistroFicha or Movimiento or Ubicacion or Certificacion);
        if (!cambioAdentro) return;
        foreach (var carro in ChangeTracker.Entries<Carro>().Where(e => e.State == EntityState.Unchanged))
            carro.State = EntityState.Modified;
    }
}
