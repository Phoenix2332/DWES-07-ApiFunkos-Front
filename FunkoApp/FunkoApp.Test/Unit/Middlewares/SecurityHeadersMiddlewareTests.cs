using FluentAssertions;
using FunkoApp.Shared.Middlewares;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;

namespace FunkoApp.Test.Unit.Middlewares;

/// <summary>
/// Tests del middleware de cabeceras de seguridad (punto 15.6).
/// Se le pasa un eslabón del conducto que no hace nada y se mira lo que deja en la
/// respuesta: el equipo mínimo de cabeceras que frena clickjacking, adivinación de
/// tipos y carga de recursos ajenos. Patrón AAA en todos los casos.
/// </summary>
[TestFixture]
[Category("Unit")]
public class SecurityHeadersMiddlewareTests
{
    [Test]
    public async Task InvokeAsync_TodaRespuesta_LlevaLasCuatroCabeceras()
    {
        // Arrange
        var contexto = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);

        // Act
        await middleware.InvokeAsync(contexto);

        // Assert
        contexto.Response.Headers["X-Content-Type-Options"].ToString().Should().Be("nosniff");
        contexto.Response.Headers["X-Frame-Options"].ToString().Should().Be("DENY");
        contexto.Response.Headers["Content-Security-Policy"].ToString().Should().Be("default-src 'self'");
        contexto.Response.Headers["Referrer-Policy"].ToString().Should().Be("strict-origin-when-cross-origin");
    }

    [Test]
    public async Task InvokeAsync_SiempreContinuaConElRestoDelConducto()
    {
        // Arrange
        var contexto = new DefaultHttpContext();
        var llegoAlSiguiente = false;
        var middleware = new SecurityHeadersMiddleware(_ =>
        {
            llegoAlSiguiente = true;
            return Task.CompletedTask;
        });

        // Act
        await middleware.InvokeAsync(contexto);

        // Assert: las cabeceras no cortan la petición, solo la protegen.
        llegoAlSiguiente.Should().BeTrue();
    }
}
