using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace FunkoApp.Test.E2E.Pages;

/// <summary>
/// Pruebas de extremo a extremo de los tres flujos de la tienda (punto 24, tarea 15):
/// acceso de usuarios, compra completa de un funko y alta de un funko con imagen.
/// Cada flujo tiene su caso de éxito y su caso fallido: credenciales que no son
/// buenas, compra sin sesión abierta y formulario de alta sin proveedor.
/// Abren Chromium contra la aplicación de Razor Pages corriendo en su puerto (5044),
/// así que hay que levantarla antes: dotnet run --project FunkoApp/FunkoApp.RazorPages
/// (y con la infraestructura de desarrollo arriba: docker compose -f docker-compose.dev.yml up -d).
/// Cada prueba trabaja con su propio contexto de navegador, sin cookies de las otras.
/// La query ?lang fija la cultura de la petición, así que la prueba sale igual en
/// cualquier equipo, sea cual sea su idioma. Los datos son sintéticos (punto 24.6) y
/// cada alta lleva un nombre único (Guid) para poder repetir la colección.
/// Cada prueba se graba en vídeo y deja capturas de pantalla en FunkoApp/TestResults
/// (ver la base PruebaPlaywright).
/// </summary>
[TestFixture]
public class FlujosTiendaPlaywrightTests : PruebaPlaywright
{
    private const string Url = "http://localhost:5044";

    /// <summary>Cuenta de administrador sembrada por UserSeeder.</summary>
    private const string AdminEmail = "admin@funkoverse.es";

    /// <summary>Clave de esa cuenta sembrada (cumple la política de claves).</summary>
    private const string AdminClave = "Clave1234!";

    /// <summary>
    /// PNG válido de 1x1 píxel para la subida: el servicio de almacenamiento comprueba
    /// la firma del fichero (punto 16), así que un simple renombre no basta.
    /// </summary>
    private static readonly byte[] PngPrueba = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Al empezar el conjunto, se comprueba que la aplicación y la base responden.</summary>
    [OneTimeSetUp]
    public Task ComprobarDisponibilidadAlEmpezar() =>
        ComprobacionDeDisponibilidad.ComprobarAsync($"{Url}/Catalogo?lang=es-ES");

    [Test]
    public async Task Login_CredencialesValidas_MuestraLaZonaPersonal()
    {
        // Arrange: la página de acceso del admin, con la cultura fijada.
        await Page.GotoAsync($"{Url}/Account/Login?lang=es-ES");
        await CapturarPaso("formulario-de-acceso");

        // Act: el admin rellena su correo y su clave y pulsa Entrar.
        await Page.Locator("input[type='email']").FillAsync(AdminEmail);
        await Page.Locator("input[type='password']").FillAsync(AdminClave);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await CapturarPaso("acceso-aceptado");

        // Assert: la identidad ya no es anónima; la zona personal enseña el correo
        // que trae la cookie de identidad y el rol de la cuenta.
        await Page.GotoAsync($"{Url}/Account/MiCuenta?lang=es-ES");
        await Expect(Page.GetByText(AdminEmail).First).ToBeVisibleAsync();
        await Expect(Page.GetByText("Rol: Administrador")).ToBeVisibleAsync();
    }

    [Test]
    public async Task Login_CredencialesNoValidas_MuestraElErrorDeAcceso()
    {
        // Arrange: la página de acceso, con la cultura fijada.
        await Page.GotoAsync($"{Url}/Account/Login?lang=es-ES");
        await CapturarPaso("formulario-de-acceso");

        // Act: se escribe el correo del admin con una clave que no es la suya.
        await Page.Locator("input[type='email']").FillAsync(AdminEmail);
        await Page.Locator("input[type='password']").FillAsync("ClaveQueNoEsLaSuya1!");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await CapturarPaso("acceso-rechazado");

        // Assert: el aviso dice que el correo o la clave no son buenos y el acceso
        // sigue en pantalla (un solo mensaje para no ayudar a un atacante).
        await Expect(Page.GetByText("El correo o la clave no son correctos")).ToBeVisibleAsync();
    }

    [Test]
    public async Task Compra_FlujoCompleto_AnadeElFunkoALaCestaYCompra()
    {
        // Arrange: la compra exige identificarse (sin sesión no hay botón Comprar).
        await Page.GotoAsync($"{Url}/Account/Login?lang=es-ES");
        await Page.Locator("input[type='email']").FillAsync(AdminEmail);
        await Page.Locator("input[type='password']").FillAsync(AdminClave);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await Page.GotoAsync($"{Url}/Catalogo?lang=es-ES");
        await CapturarPaso("catalogo");

        // Se toma el primer funko con stock disponible y se recuerda su nombre para
        // comprobar después que la línea de la cesta es la de ese funko (comparar
        // el dato real, no un valor fijo que la siembra pueda mover).
        var tarjeta = Page.Locator("article.product-card:has(button:has-text('Añadir al carrito'):not([disabled]))").First;
        var nombre = (await tarjeta.Locator("h3 a").InnerTextAsync()).Trim();
        nombre.Should().NotBeNullOrWhiteSpace("el catálogo sembrado debe tener al menos un funko con stock");

        // Act: se añade a la cesta. El POST hace PRG y el aviso llega en TempData.
        await tarjeta.GetByRole(AriaRole.Button, new() { Name = "Añadir al carrito" }).ClickAsync();

        // Assert (paso intermedio): el aviso se muestra en el diálogo de la aplicación
        // y, al cerrarlo, la cesta tiene la línea del funko elegido y el botón Comprar.
        await Expect(Page.GetByText("Funko añadido al carrito.")).ToBeVisibleAsync();
        await Page.Locator("#app-dialog-ok").ClickAsync();
        await Expect(Page.GetByText(nombre).First).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Comprar" })).ToBeVisibleAsync();
        await CapturarPaso("en-la-cesta");

        // Act: se pide comprar y se acepta la confirmación del diálogo (data-confirm).
        await Page.GetByRole(AriaRole.Button, new() { Name = "Comprar" }).ClickAsync();
        await Expect(Page.GetByText("¿Confirmas la compra? Se descontará el stock disponible."))
            .ToBeVisibleAsync();
        await Page.Locator("#app-dialog-ok").ClickAsync();

        // Assert: la compra se completa y la cesta queda vacía de nuevo.
        await Expect(Page.GetByText("Compra realizada correctamente. ¡Gracias!")).ToBeVisibleAsync();
        await Page.Locator("#app-dialog-ok").ClickAsync();
        await CapturarPaso("compra-realizada");
        await Expect(Page.GetByText("Tu carrito está vacío")).ToBeVisibleAsync();
    }

    [Test]
    public async Task Compra_SinSesion_MandaAlAccesoYNoAnadeALaCesta()
    {
        // Arrange: el catálogo abierto sin identificarse (no se entra con el admin).
        await Page.GotoAsync($"{Url}/Catalogo?lang=es-ES");
        var tarjeta = Page.Locator("article.product-card:has(button:has-text('Añadir al carrito'):not([disabled]))").First;
        await CapturarPaso("catalogo-sin-sesion");

        // Act: se intenta añadir a la cesta sin tener sesión abierta.
        await tarjeta.GetByRole(AriaRole.Button, new() { Name = "Añadir al carrito" }).ClickAsync();
        await CapturarPaso("compra-rechazada");

        // Assert: comprar es de quien se ha identificado: el handler no añade nada y
        // manda a la página de acceso, y al mirar la cesta sigue vacía.
        await Expect(Page).ToHaveURLAsync(new Regex("/Account/Login"));
        await Page.GotoAsync($"{Url}/Carrito?lang=es-ES");
        await CapturarPaso("cesta-vacia");
        await Expect(Page.GetByText("Tu carrito está vacío")).ToBeVisibleAsync();
    }

    [Test]
    public async Task Alta_FlujoCompleto_CreaElFunkoConImagenYSeVeEnElPanel()
    {
        // Arrange: la gestión es solo del Admin, así que primero se accede con su cuenta.
        await Page.GotoAsync($"{Url}/Account/Login?lang=es-ES");
        await Page.Locator("input[type='email']").FillAsync(AdminEmail);
        await Page.Locator("input[type='password']").FillAsync(AdminClave);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await Page.GotoAsync($"{Url}/Admin/Funkos?lang=es-ES");
        var nombre = $"Funko E2E {Guid.NewGuid():N}";
        await CapturarPaso("panel-de-administracion");

        // Act: el formulario se rellena con datos sintéticos y una imagen de subida.
        await Page.Locator("input[name='Alta.Nombre']").FillAsync(nombre);
        await Page.Locator("select[name='Alta.CategoriaCatalogoId']")
            .SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Page.Locator("select[name='Alta.ProveedorId']")
            .SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Page.Locator("input[name='Alta.Anio']").FillAsync("2024");
        await Page.Locator("input[name='Alta.PrecioReferencia']").FillAsync("19.99");
        await Page.Locator("input[type='file']").SetInputFilesAsync(new FilePayload
        {
            Name = "funko-e2e.png",
            MimeType = "image/png",
            Buffer = PngPrueba
        });
        await CapturarPaso("formulario-relleno");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Crear Funko" }).ClickAsync();

        // Assert: el aviso de éxito se muestra en el diálogo de la aplicación; al
        // cerrarlo, el funko aparece en el panel con su nombre único y su imagen está
        // guardada en el almacén (la ruta de subida, no la imagen de por defecto).
        await Expect(Page.Locator("#app-dialog[data-kind='success']")).ToBeVisibleAsync();
        await Page.Locator("#app-dialog-ok").ClickAsync();
        var item = Page.Locator("article.admin-item").Filter(new() { HasText = nombre });
        await Expect(item).ToBeVisibleAsync();
        await Expect(item.Locator("img")).ToHaveAttributeAsync("src", new Regex("uploads/funkos"));
    }

    [Test]
    public async Task Alta_SinProveedor_MuestraElErrorDeValidacion()
    {
        // Arrange: el panel del admin, con su sesión abierta y el formulario de alta.
        await Page.GotoAsync($"{Url}/Account/Login?lang=es-ES");
        await Page.Locator("input[type='email']").FillAsync(AdminEmail);
        await Page.Locator("input[type='password']").FillAsync(AdminClave);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await Page.GotoAsync($"{Url}/Admin/Funkos?lang=es-ES");
        await CapturarPaso("formulario-de-alta");

        // Act: se manda el formulario con todo correcto menos el proveedor, que se
        // queda en su opción vacía (el alta exige elegir uno).
        await Page.Locator("input[name='Alta.Nombre']").FillAsync("Funko E2E sin proveedor");
        await Page.Locator("select[name='Alta.CategoriaCatalogoId']")
            .SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Page.Locator("input[name='Alta.Anio']").FillAsync("2024");
        await Page.Locator("input[name='Alta.PrecioReferencia']").FillAsync("19.99");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Crear Funko" }).ClickAsync();
        await CapturarPaso("error-de-validacion");

        // Assert: el campo proveedor pide que se elija uno, el formulario sigue en
        // pantalla y no aparece el aviso de éxito del diálogo: no se crea el Funko.
        await Expect(Page.Locator("[data-valmsg-for='Alta.ProveedorId']"))
            .ToContainTextAsync("Selecciona un proveedor.");
        await Expect(Page.Locator("#app-dialog[data-kind='success']")).Not.ToBeVisibleAsync();
    }

    /// <summary>Al terminar el conjunto, se borran las imágenes de prueba subidas.</summary>
    [OneTimeTearDown]
    public void LimpiarSubidasAlTerminar() => LimpiezaDeSubidas.BorrarImagenesDePrueba();
}
