using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Etiqueta.Infraestructura;

public static class Registro
{
    // Alcance del token de Microsoft Entra ID para Azure Database for PostgreSQL.
    private static readonly TokenRequestContext AlcancePostgres = new(["https://ossrdbms-aad.database.windows.net/.default"]);

    public static IServiceCollection AgregarInfraestructura(this IServiceCollection servicios, IConfiguration configuracion)
    {
        var cadena = configuracion.GetConnectionString("Etiqueta")
            ?? throw new InvalidOperationException("Falta la cadena de conexión «Etiqueta».");
        var conEntraId = configuracion.GetValue<bool>("Base:EntraId");

        servicios.AddDbContext<ContextoEtiqueta>(o => o
            .UseNpgsql(cadena, npgsql =>
            {
                // En Azure no hay contraseña de base de datos: la API entra con su identidad administrada
                // y, en el PC de desarrollo, con la sesión de Azure CLI. El token se renueva solo.
                if (conEntraId)
                {
                    var credencial = new DefaultAzureCredential();
                    npgsql.ConfigureDataSource(ds => ds.UsePeriodicPasswordProvider(
                        async (_, cancelar) => (await credencial.GetTokenAsync(AlcancePostgres, cancelar)).Token,
                        TimeSpan.FromMinutes(50), TimeSpan.FromSeconds(5)));
                }
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            })
            .UseSnakeCaseNamingConvention());

        // Las llaves que cifran la cookie de sesión se guardan en la base:
        // así una nueva publicación o un reinicio no cierran la sesión de nadie.
        servicios.AddDataProtection()
            .SetApplicationName("etiqueta-calidad")
            .PersistKeysToDbContext<ContextoEtiqueta>();

        servicios.AddIdentityCore<UsuarioPlanta>(o =>
            {
                o.User.RequireUniqueEmail = false;
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789._-";
                o.Password.RequiredLength = 10;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequireUppercase = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ContextoEtiqueta>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        return servicios;
    }
}
