using Etiqueta.Dominio;
using Microsoft.AspNetCore.Identity;

namespace Etiqueta.Infraestructura;

// Cuenta de una persona de la planta. Cada persona tiene un solo rol y un solo sello.
public sealed class UsuarioPlanta : IdentityUser<Guid>
{
    public string Nombre { get; set; } = "";
    public string Iniciales { get; set; } = "";
    public Rol Rol { get; set; }
    public BaseLinea? Base { get; set; }
    public string? Puesto { get; set; }
    public string Idioma { get; set; } = "es";
    public bool Activo { get; set; } = true;
    // La contraseña la puso administración: al entrar, la persona tiene que cambiarla antes de trabajar.
    public bool DebeCambiarClave { get; set; }

    public Usuario ADominio() => new(Id, Nombre, Iniciales, Rol, Base, Puesto);
}
