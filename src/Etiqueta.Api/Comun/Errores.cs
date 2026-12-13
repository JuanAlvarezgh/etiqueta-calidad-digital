using Etiqueta.Dominio;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Etiqueta.Api.Comun;

// Convierte las excepciones conocidas en ProblemDetails: 422 regla de negocio, 409 conflicto de concurrencia.
// Además del texto en español, el error lleva «codigo» y «datos» para que la app lo muestre en el idioma de la persona.
public sealed class ManejadorErrores(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken cancelar)
    {
        (int codigo, string titulo, Mensaje? mensaje) = error switch
        {
            ReglaDeNegocioException e => (422, "Regla de negocio", e.Mensaje),
            DbUpdateConcurrencyException => (409, "Conflicto", Mensaje.De("comun.conflicto", "Este registro ya cambió; actualice la pantalla.")),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (409, "Conflicto", Mensaje.De("comun.conflicto", "Ese cambio entra en conflicto con un registro existente.")),
            BadHttpRequestException e => (400, "Datos inválidos", Mensaje.De("comun.datosInvalidos", e.Message)),
            _ => (500, "Error del servidor", null),
        };

        http.Response.StatusCode = codigo;
        var contexto = new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = error,
            ProblemDetails = { Status = codigo, Title = titulo, Detail = mensaje?.Texto },
        };
        if (mensaje is not null) Problema.Anotar(contexto.ProblemDetails.Extensions, mensaje);
        return await problemas.TryWriteAsync(contexto);
    }
}

// Respuestas de error escritas en los endpoints, con el mismo código y datos que las reglas de negocio.
public static class Problema
{
    public static IResult Con(int estado, string codigo, string texto, object? datos = null) => Con(estado, Mensaje.De(codigo, texto, datos));

    public static IResult Con(int estado, Mensaje m)
    {
        var extensiones = new Dictionary<string, object?>();
        Anotar(extensiones, m);
        return Results.Problem(m.Texto, statusCode: estado, extensions: extensiones);
    }

    public static void Anotar(IDictionary<string, object?> extensiones, Mensaje m)
    {
        extensiones["codigo"] = m.Codigo;
        extensiones["datos"] = m.Datos;
    }
}
