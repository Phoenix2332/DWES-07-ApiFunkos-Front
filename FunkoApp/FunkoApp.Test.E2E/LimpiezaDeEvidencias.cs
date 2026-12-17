using NUnit.Framework;

namespace FunkoApp.Test.E2E;

/// <summary>
/// Limpieza de las evidencias (vídeos y capturas) de las ejecuciones anteriores, para
/// que FunkoApp/TestResults solo guarde las de la última: sin esto, cada corrida dejaría
/// sus ficheros junto a los de las anteriores y habría que mirar las fechas para saber
/// cuáles son los buenos. Se ejecuta una sola vez por corrida, antes de la primera
/// prueba, y solo toca las dos carpetas que crea PruebaPlaywright (capturas y videos).
/// Como toda la evidencia, el borrado nunca debe tumbar la prueba: si un fichero está
/// bloqueado (porque alguien está viendo un vídeo), esa carpeta se queda como está.
/// </summary>
public static class LimpiezaDeEvidencias
{
    /// <summary>Marca de que la corrida actual ya ha limpiado (una sola vez).</summary>
    private static int _limpiado;

    /// <summary>
    /// Borra las carpetas de capturas y vídeos de las ejecuciones anteriores. La
    /// primera llamada de la corrida limpia; el resto no hace nada.
    /// </summary>
    public static void BorrarEvidenciasAnteriores()
    {
        if (Interlocked.Exchange(ref _limpiado, 1) == 1) return;

        // El proyecto de pruebas vive en FunkoApp/FunkoApp.Test.E2E/bin/Debug/net10.0,
        // así que cuatro carpetas arriba está la solución FunkoApp con sus resultados
        // (la misma cuenta que LimpiezaDeSubidas y PruebaPlaywright).
        var carpetaSolucion = Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory, "..", "..", "..", ".."));

        foreach (var carpeta in new[] { "capturas", "videos" })
        {
            var ruta = Path.Combine(carpetaSolucion, "TestResults", carpeta);
            try
            {
                if (Directory.Exists(ruta)) Directory.Delete(ruta, recursive: true);
            }
            catch (Exception)
            {
                // Un fichero bloqueado no debe impedir que corran las pruebas.
            }
        }
    }
}
