using System.Collections.Concurrent;
using FunkoApp.Shared.Config;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace FunkoApp.Shared.Middlewares;

/// <summary>
/// Límite de peticiones por ventana (punto 15.7): cuenta las peticiones de cada IP y
/// corta con <c>429 Too Many Requests</c> y su cabecera <c>Retry-After</c> cuando se
/// pasa el cupo. Las respuestas bloqueadas ni siquiera llegan al endpoint: el trabajo
/// del servidor se ahorra por completo. Tres niveles, como la tabla del apunte: general
/// (techo de cortesía), escrituras (más caras) y autenticación (para frenar la fuerza
/// bruta sobre el acceso). Va antes de los endpoints.
/// </summary>
/// <param name="next">Siguiente eslabón del conducto.</param>
/// <param name="opciones">Reglas por nivel, de la sección <c>RateLimit</c>.</param>
public class RateLimitMiddleware(RequestDelegate next, IOptions<RateLimitConfig> opciones)
{
    private readonly RequestDelegate _next = next;
    private readonly RateLimitConfig _opciones = opciones.Value;

    /// <summary>
    /// Contadores por IP y nivel de esta aplicación: peticiones en la ventana y cuándo
    /// empezó la ventana. Vive en la instancia del middleware, una por aplicación.
    /// </summary>
    private readonly ConcurrentDictionary<string, Contador> _contadores = new();

    /// <summary>
    /// Cuenta la petición en sus niveles y decide si pasa o recibe el 429.
    /// </summary>
    /// <param name="context">Contexto HTTP de la petición.</param>
    /// <returns>Tarea asíncrona.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "local";
        var ruta = context.Request.Path.Value ?? "/";

        // Autenticación: la regla más estricta, donde más duele la fuerza bruta.
        if (ruta.StartsWith("/Account/Login", StringComparison.OrdinalIgnoreCase))
        {
            if (Supera($"acceso:{ip}", _opciones.VentanaAutenticacionSegundos, _opciones.MaximoAutenticacion, context))
            {
                return;
            }
        }

        // Escrituras: los POST cuestan más caros que las lecturas.
        if (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method) ||
            HttpMethods.IsDelete(context.Request.Method))
        {
            if (Supera($"escritura:{ip}", _opciones.VentanaEscrituraSegundos, _opciones.MaximoEscritura, context))
            {
                return;
            }
        }

        // General: el techo de cortesía para cualquiera.
        if (Supera($"general:{ip}", _opciones.VentanaGeneralSegundos, _opciones.MaximoGeneral, context))
        {
            return;
        }

        await _next(context);
    }

    /// <summary>
    /// Suma la petición al contador de su nivel y responde si se ha pasado el cupo.
    /// </summary>
    /// <param name="clave">Clave del contador (nivel e IP).</param>
    /// <param name="ventanaSegundos">Duración de la ventana, en segundos.</param>
    /// <param name="maximo">Peticiones admitidas en la ventana.</param>
    /// <param name="context">Contexto HTTP, para escribir la respuesta.</param>
    /// <returns>Verdadero si la petición se corta con 429.</returns>
    private bool Supera(string clave, int ventanaSegundos, int maximo, HttpContext context)
    {
        var contador = _contadores.GetOrAdd(clave, _ => new Contador());
        int cuenta;

        lock (contador)
        {
            var ahora = DateTime.UtcNow;

            // Pasada la ventana, el contador vuelve a empezar.
            if (ahora - contador.Inicio > TimeSpan.FromSeconds(ventanaSegundos))
            {
                contador.Inicio = ahora;
                contador.Cuenta = 0;
            }

            contador.Cuenta++;
            cuenta = contador.Cuenta;
        }

        if (cuenta <= maximo)
        {
            return false;
        }

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers["Retry-After"] = ventanaSegundos.ToString();
        return true;
    }

    /// <summary>Peticiones de una ventana e inicio de esa ventana.</summary>
    private sealed class Contador
    {
        /// <summary>Peticiones contadas en la ventana actual.</summary>
        public int Cuenta;

        /// <summary>Momento en que empezó la ventana actual.</summary>
        public DateTime Inicio = DateTime.UtcNow;
    }
}
