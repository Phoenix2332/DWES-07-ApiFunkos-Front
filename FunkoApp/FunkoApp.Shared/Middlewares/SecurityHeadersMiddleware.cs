using Microsoft.AspNetCore.Http;

namespace FunkoApp.Shared.Middlewares;

/// <summary>
/// Cabeceras de seguridad (punto 15.6): la fachada que el navegador lee antes de pintar
/// nada. Se engancha antes de los endpoints para que las lleven también las respuestas
/// de error. Con <c>default-src 'self'</c> el navegador solo carga recursos del propio
/// origen: esa es la segunda línea de defensa anti-XSS, detrás del escapado de Razor.
/// Por eso los scripts de las vistas viven en ficheros de <c>wwwroot/js</c> y no como
/// código en línea dentro del HTML.
/// </summary>
/// <param name="next">Siguiente eslabón del conducto.</param>
public class SecurityHeadersMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    /// <summary>
    /// Escribe las cabeceras en la respuesta y continúa con el resto del conducto.
    /// </summary>
    /// <param name="context">Contexto HTTP de la petición.</param>
    /// <returns>Tarea asíncrona.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Content-Security-Policy"] = "default-src 'self'";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        await _next(context);
    }
}
