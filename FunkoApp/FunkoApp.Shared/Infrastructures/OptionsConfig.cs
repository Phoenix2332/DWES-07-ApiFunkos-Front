using FunkoApp.Shared.Config;

namespace FunkoApp.Shared.Infrastructures;

/// <summary>
/// Configuración de las opciones tipadas: liga la sección del JSON a su clase y
/// declara la validación que se ejecuta al arrancar. Si la sección obligatoria viene
/// vacía, la aplicación no llega a escuchar peticiones: falla en el arranque, no a
/// mitad de una petición (punto 20, tarea 12 de la práctica).
/// </summary>
public static class OptionsConfig
{
    /// <summary>
    /// Liga la sección <c>Tienda</c> a su clase tipada y añade la validación de
    /// <see cref="TiendaConfig" /> con <c>ValidateOnStart</c>.
    /// </summary>
    /// <param name="services">Colección de servicios.</param>
    /// <param name="configuration">Configuración de la aplicación (appsettings + secretos + variables de entorno).</param>
    /// <returns>IServiceCollection para encadenar.</returns>
    public static IServiceCollection AddAppOptions(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1) La sección se convierte en un objeto que viaja por inyección.
        services.Configure<TiendaConfig>(configuration.GetSection("Tienda"));

        // Las reglas del límite de peticiones (punto 15.7) también viven en la
        // configuración: cada entorno pone las suyas.
        services.Configure<RateLimitConfig>(configuration.GetSection("RateLimit"));

        // 2) Validación al arrancar: el nombre es obligatorio. ValidateOnStart ejecuta
        //    la validación al crear el primer resolutor de opciones, es decir, en el
        //    arranque, y no cuando ya haya tráfico.
        services.AddOptions<TiendaConfig>()
            .Validate(
                config => !string.IsNullOrWhiteSpace(config.Nombre),
                "Tienda:Nombre no puede estar vacío: revisa appsettings.json y la variante del entorno.")
            .ValidateOnStart();

        return services;
    }
}
