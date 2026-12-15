namespace FunkoApp.Shared.Config;

/// <summary>
/// Reglas del límite de peticiones (punto 15.7), por niveles: general, escrituras y
/// autenticación. Los valores por defecto son los de la tabla del apunte; cada entorno
/// redefine los suyos en su <c>appsettings</c> (en Development se relajan para poder
/// trabajar y ejecutar las suites, que martillean la aplicación).
/// </summary>
public record RateLimitConfig
{
    /// <summary>Ventana del nivel general, en segundos.</summary>
    public int VentanaGeneralSegundos { get; init; } = 10;

    /// <summary>Peticiones generales admitidas por ventana y IP (techo de cortesía).</summary>
    public int MaximoGeneral { get; init; } = 5;

    /// <summary>Ventana del nivel de escritura, en segundos.</summary>
    public int VentanaEscrituraSegundos { get; init; } = 60;

    /// <summary>POST admitidos por ventana y IP (los POST cuestan más caros).</summary>
    public int MaximoEscritura { get; init; } = 20;

    /// <summary>Ventana del nivel de autenticación, en segundos.</summary>
    public int VentanaAutenticacionSegundos { get; init; } = 60;

    /// <summary>Intentos de acceso admitidos por ventana y IP (fuerza bruta).</summary>
    public int MaximoAutenticacion { get; init; } = 10;
}
