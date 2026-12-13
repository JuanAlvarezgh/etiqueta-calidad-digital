namespace Etiqueta.Api.Sesion;

// Nombre corto del aparato desde el que se entró, sacado del navegador: «app Android», «Chrome · Android»,
// «Safari · iPhone», «Edge · Windows». Sirve para ver desde dónde se hizo cada acción y para reconocer un
// celular al cerrar su sesión. Es solo el tipo de aparato: no identifica a la persona ni al equipo.
public static class Aparatos
{
    public static string? Describir(string? agente)
    {
        if (string.IsNullOrWhiteSpace(agente)) return null;
        // La app instalada de Android muestra la interfaz en un WebView, que el navegador marca con «; wv)».
        if (agente.Contains("Android") && agente.Contains("; wv)")) return "app Android";

        string? sistema =
            agente.Contains("Android") ? "Android" :
            agente.Contains("iPhone") ? "iPhone" :
            agente.Contains("iPad") ? "iPad" :
            agente.Contains("Windows") ? "Windows" :
            agente.Contains("Macintosh") ? "Mac" :
            agente.Contains("Linux") ? "Linux" : null;
        // El orden importa: Edge y Samsung también dicen «Chrome», y Chrome también dice «Safari».
        string? navegador =
            agente.Contains("Edg/") || agente.Contains("EdgA/") || agente.Contains("EdgiOS/") ? "Edge" :
            agente.Contains("SamsungBrowser/") ? "Samsung Internet" :
            agente.Contains("Firefox/") || agente.Contains("FxiOS/") ? "Firefox" :
            agente.Contains("CriOS/") || agente.Contains("Chrome/") ? "Chrome" :
            agente.Contains("Safari/") ? "Safari" : null;

        return (navegador, sistema) switch
        {
            (null, null) => null,
            (null, _) => sistema,
            (_, null) => navegador,
            _ => $"{navegador} · {sistema}",
        };
    }
}
