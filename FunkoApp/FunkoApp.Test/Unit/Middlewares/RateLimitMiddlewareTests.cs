using FluentAssertions;
using FunkoApp.Shared.Config;
using FunkoApp.Shared.Middlewares;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace FunkoApp.Test.Unit.Middlewares;

/// <summary>
/// Tests del middleware de límite de peticiones (punto 15.7): las reglas por niveles de
/// su tabla (general, escrituras y autenticación) y el castigo con 429 y Retry-After.
/// Cada test monta su propio middleware con cupos pequeños, para ver el corte en pocas
/// llamadas. Patrón AAA en todos los casos.
/// </summary>
[TestFixture]
[Category("Unit")]
public class RateLimitMiddlewareTests
{
    /// <summary>
    /// Ejecuta varias peticiones contra el middleware y cuenta cuántas pasan y cuántas
    /// quedan cortadas con 429.
    /// </summary>
    /// <param name="middleware">Middleware bajo prueba.</param>
    /// <param name="veces">Peticiones a ejecutar.</param>
    /// <param name="ruta">Ruta de cada petición.</param>
    /// <param name="metodo">Método HTTP de cada petición.</param>
    /// <returns>El número de peticiones que pasaron y el contexto de la última.</returns>
    private static async Task<(int Pasadas, DefaultHttpContext Ultimo)> ProbarAsync(
        RateLimitMiddleware middleware, int veces, string ruta = "/", string metodo = "GET")
    {
        var pasadas = 0;
        DefaultHttpContext ultimo = new();

        for (var i = 0; i < veces; i++)
        {
            ultimo = new DefaultHttpContext();
            ultimo.Request.Path = ruta;
            ultimo.Request.Method = metodo;
            await middleware.InvokeAsync(ultimo);

            if (ultimo.Response.StatusCode != StatusCodes.Status429TooManyRequests)
            {
                pasadas++;
            }
        }

        return (pasadas, ultimo);
    }

    [Test]
    public async Task General_SuperadoElCupo_LasUltimasDan429ConRetryAfter()
    {
        // Arrange: cupo de 3 peticiones generales por ventana de 10 segundos.
        var middleware = new RateLimitMiddleware(
            _ => Task.CompletedTask,
            Options.Create(new RateLimitConfig { VentanaGeneralSegundos = 10, MaximoGeneral = 3 }));

        // Act: cinco peticiones seguidas desde la misma IP (sin IP, cuenta como "local").
        var (pasadas, ultimo) = await ProbarAsync(middleware, veces: 5);

        // Assert: las dos últimas se cortan con 429 y dicen cuándo volver.
        pasadas.Should().Be(3, "solo pasan las que caben en el cupo de la ventana");
        ultimo.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        ultimo.Response.Headers["Retry-After"].ToString().Should().Be("10");
    }

    [Test]
    public async Task Acceso_SuCupoEsMasEstrictoYFrenaLaFuerzaBruta()
    {
        // Arrange: el acceso admite 2 intentos por ventana, con el general muy holgado.
        var middleware = new RateLimitMiddleware(
            _ => Task.CompletedTask,
            Options.Create(new RateLimitConfig
            {
                VentanaAutenticacionSegundos = 60,
                MaximoAutenticacion = 2,
                MaximoGeneral = 1000
            }));

        // Act: cuatro intentos de acceso seguidos.
        var (pasadas, _) = await ProbarAsync(middleware, veces: 4, ruta: "/Account/Login");

        // Assert: los dos últimos intentos ya no llegan al formulario.
        pasadas.Should().Be(2);
    }

    [Test]
    public async Task Escrituras_SuperadoElCupo_LosPostQuedanCortados()
    {
        // Arrange: el nivel de escritura admite 2 POST por ventana.
        var middleware = new RateLimitMiddleware(
            _ => Task.CompletedTask,
            Options.Create(new RateLimitConfig
            {
                VentanaEscrituraSegundos = 60,
                MaximoEscritura = 2,
                MaximoGeneral = 1000
            }));

        // Act: cuatro POST seguidos.
        var (pasadas, _) = await ProbarAsync(middleware, veces: 4, metodo: "POST");

        // Assert
        pasadas.Should().Be(2);
    }
}
