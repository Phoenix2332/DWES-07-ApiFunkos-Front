namespace FunkoApp.Test.E2E;

/// <summary>
/// Comprobación previa de las pruebas E2E: antes de lanzar los flujos, la aplicación
/// debe responder con su catálogo. Esa petición pasa por la aplicación, la caché y la
/// base de datos (en Development el arranque vacía la caché del catálogo y vuelve a
/// sembrar la base, así que la primera lectura consulta PostgreSQL), de modo que si el
/// entorno aún no está listo la colección se detiene aquí, con un mensaje que dice qué
/// levantar, y no a mitad del primer flujo con un timeout que no explica nada.
/// Es el equivalente al healthcheck del material de E2E (esperar a que la aplicación
/// esté sana antes de lanzar la colección): unos intentos acotados y, si siguen
/// fallando, el motivo y los comandos de arranque.
/// </summary>
public static class ComprobacionDeDisponibilidad
{
    /// <summary>Intentos antes de dar la aplicación por no disponible.</summary>
    private const int Intentos = 5;

    /// <summary>Pausa entre intentos, en milisegundos.</summary>
    private const int PausaEntreIntentos = 2000;

    /// <summary>
    /// Comprueba que la aplicación responde en <paramref name="url"/> con un 200.
    /// </summary>
    /// <param name="url">Página del catálogo de la visión bajo prueba.</param>
    /// <exception cref="InvalidOperationException">Si tras los intentos sigue sin responder.</exception>
    public static async Task ComprobarAsync(string url)
    {
        using var cliente = new HttpClient();
        var motivo = "";

        for (var intento = 1; intento <= Intentos; intento++)
        {
            try
            {
                var respuesta = await cliente.GetAsync(url);
                if ((int)respuesta.StatusCode == 200) return;
                motivo = $"la aplicación responde con el código {(int)respuesta.StatusCode}";
            }
            catch (Exception e)
            {
                motivo = e.Message;
            }

            // La pausa entre intentos es la del healthcheck, no una espera de prueba:
            // las esperas de las pruebas las sigue haciendo Playwright solo.
            if (intento < Intentos) await Task.Delay(PausaEntreIntentos);
        }

        throw new InvalidOperationException(
            $"La aplicación no está disponible en {url} tras {Intentos} intentos: {motivo}. " +
            "Levanta antes la infraestructura y la aplicación:\n" +
            "  docker compose -f docker-compose.dev.yml up -d --wait\n" +
            "  dotnet run --project FunkoApp/FunkoApp.RazorPages  (o FunkoApp/FunkoApp.Mvc)");
    }
}
