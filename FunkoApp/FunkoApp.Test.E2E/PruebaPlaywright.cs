using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

namespace FunkoApp.Test.E2E;

/// <summary>
/// Base común de las pruebas E2E de Playwright. Cada prueba:
///  - abre Chromium con la ventana visible en el escritorio y una pequeña pausa entre
///    acciones (SlowMo), para poder seguir el flujo "en directo";
///  - graba su vídeo en FunkoApp/TestResults/videos/<Clase>.<Metodo>.webm;
///  - guarda capturas de pantalla en FunkoApp/TestResults/capturas/<Clase>.<Metodo>/:
///    las que pida la prueba con <see cref="CapturarPaso"/> y, al terminar, fin.png
///    (o fallo.png si la prueba falla).
/// Ajustes por variables de entorno: E2E_HEADLESS=1 corre sin ventana (para CI) y
/// E2E_SLOWMO=<milisegundos> cambia la pausa entre acciones (0 la quita).
/// Al empezar la corrida se borran las evidencias anteriores (ver LimpiezaDeEvidencias),
/// de modo que TestResults solo guarda las de la última ejecución.
/// </summary>
public abstract class PruebaPlaywright : PlaywrightTest
{
    /// <summary>Tamaño de la ventana y del vídeo (el mismo: el vídeo sale nítido).</summary>
    private const int Ancho = 1280;
    private const int Alto = 720;

    /// <summary>Con ventana visible salvo que se pida headless; 250 ms de pausa por defecto.</summary>
    private static readonly bool SinVentana = Environment.GetEnvironmentVariable("E2E_HEADLESS") == "1";
    private static readonly int PausaEntreAcciones = LeerPausa();

    /// <summary>La página donde trabaja la prueba (con su propio navegador y contexto).</summary>
    public IPage Page { get; private set; } = null!;

    private IBrowser _navegador = null!;
    private IBrowserContext _contexto = null!;
    private string _nombre = "";
    private string _carpetaCapturas = "";
    private string _rutaVideo = "";
    private int _contadorDePasos;

    [SetUp]
    public async Task AbrirNavegador()
    {
        // La primera prueba de la corrida borra las evidencias anteriores, para que
        // TestResults se quede solo con las de esta ejecución.
        LimpiezaDeEvidencias.BorrarEvidenciasAnteriores();

        _nombre = NombreDeLaPrueba();
        _contadorDePasos = 1;

        var carpetaResultados = CarpetaDeResultados();
        _carpetaCapturas = Path.Combine(carpetaResultados, "capturas", _nombre);
        _rutaVideo = Path.Combine(carpetaResultados, "videos", _nombre + ".webm");
        var carpetaDelVideo = Path.Combine(carpetaResultados, "videos", _nombre);
        Directory.CreateDirectory(_carpetaCapturas);
        Directory.CreateDirectory(carpetaDelVideo);

        _navegador = await BrowserType.LaunchAsync(new()
        {
            Headless = SinVentana,
            SlowMo = PausaEntreAcciones
        });

        // Playwright guarda el vídeo con un nombre generado dentro de esa carpeta al
        // cerrar el contexto; GuardarEvidencias lo renombra a <Clase>.<Metodo>.webm.
        _contexto = await _navegador.NewContextAsync(new()
        {
            RecordVideoDir = carpetaDelVideo,
            RecordVideoSize = new() { Width = Ancho, Height = Alto },
            ViewportSize = new() { Width = Ancho, Height = Alto }
        });
        Page = await _contexto.NewPageAsync();
    }

    /// <summary>
    /// Guarda una captura de pantalla del paso actual, numerada por orden de llamada
    /// (p. ej. "catalogo" da 01-catalogo.png) en la carpeta de capturas de la prueba.
    /// </summary>
    public async Task CapturarPaso(string paso)
    {
        await Page.ScreenshotAsync(new()
        {
            Path = Path.Combine(_carpetaCapturas, $"{_contadorDePasos:00}-{paso}.png"),
            FullPage = true
        });
        _contadorDePasos++;
    }

    [TearDown]
    public async Task GuardarEvidencias()
    {
        // Captura final (o del fallo) mientras la página sigue viva. La evidencia
        // nunca debe tumbar la prueba, así que todo va protegido.
        try
        {
            var fallo = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;
            await Page.ScreenshotAsync(new()
            {
                Path = Path.Combine(_carpetaCapturas, fallo ? "fallo.png" : "fin.png"),
                FullPage = true
            });
        }
        catch (Exception)
        {
            // La página puede no haber llegado a abrirse si la prueba falló al empezar.
        }

        // El vídeo solo se materializa al cerrar el contexto: se cierra, se toma la
        // ruta que Playwright ha escrito y se renombra a <Clase>.<Metodo>.webm.
        try
        {
            var video = Page?.Video;
            await _contexto.CloseAsync();
            if (video is not null)
            {
                var rutaGenerada = await video.PathAsync();
                if (!string.IsNullOrEmpty(rutaGenerada) && File.Exists(rutaGenerada))
                {
                    File.Move(rutaGenerada, _rutaVideo, overwrite: true);
                    Directory.Delete(Path.GetDirectoryName(rutaGenerada)!, recursive: true);
                }
            }
        }
        catch (Exception)
        {
            // Si el renombre falla, el vídeo queda en su carpeta con el nombre generado.
        }

        try
        {
            await _navegador.CloseAsync();
        }
        catch (Exception)
        {
            // El navegador puede haberse cerrado ya.
        }
    }

    /// <summary>La pausa entre acciones en milisegundos (250 por defecto).</summary>
    private static int LeerPausa() =>
        int.TryParse(Environment.GetEnvironmentVariable("E2E_SLOWMO"), out var ms) && ms >= 0 ? ms : 250;

    /// <summary>Nombre de fichero de la prueba actual: <Clase>.<Metodo>.</summary>
    private static string NombreDeLaPrueba()
    {
        var prueba = TestContext.CurrentContext.Test;
        var clase = (prueba.ClassName ?? "prueba").Split('.').Last();
        return Sanea($"{clase}.{prueba.MethodName}");
    }

    /// <summary>Quita de un nombre los caracteres que Windows no admite en ficheros.</summary>
    private static string Sanea(string nombre) =>
        Regex.Replace(nombre, $"[{Regex.Escape(new string(Path.GetInvalidFileNameChars()))}]", "-");

    /// <summary>
    /// La carpeta TestResults de la solución FunkoApp, junto a los dos proyectos de
    /// la aplicación (este vive en FunkoApp/FunkoApp.Test.E2E/bin/Debug/net10.0, así
    /// que cuatro carpetas arriba está la solución: la misma cuenta que LimpiezaDeSubidas).
    /// </summary>
    private static string CarpetaDeResultados()
    {
        var carpetaSolucion = Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory, "..", "..", "..", ".."));
        return Path.Combine(carpetaSolucion, "TestResults");
    }
}
