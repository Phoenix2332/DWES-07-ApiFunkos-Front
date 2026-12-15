using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.AspNetCore.ResponseCompression;
using FunkoApp.Shared.Binders;
using FunkoApp.Shared.Infrastructures;
using FunkoApp.Shared.Middlewares;

// ============================================================
// FunkoApp - visión MVC
// .NET 10 · C# 14 · EF Core InMemory · sin servicios externos
//
// Cambia el motor de vista, no el negocio: Models, Dtos, Mappers,
// Data, Services e Infrastructures viven en FunkoApp.Shared.
// Lo nuevo es Controllers/ y Views/.
// ============================================================

var builder = WebApplication.CreateBuilder(args);

// 1) MVC: controladores + vistas. En Razor Pages era AddRazorPages().
//    Esto registra el enrutado por convención (controller/action/id),
//    la localización de vistas y los Tag Helpers del SDK.
builder.Services.AddControllersWithViews(options =>
{
    // El binder de decimales se registra en la primera posición para que gane al
    // de por defecto: el precio con punto decimal se lee con cultura invariable (tarea 7).
    options.ModelBinderProviders.Insert(0, new DecimalModelBinderProvider());
})
// Registra IHtmlLocalizer para las vistas MVC y la localización de DataAnnotations.
.AddViewLocalization()
.AddDataAnnotationsLocalization();

// 2) Capa de negocio, base de datos, sesión e identidad: todo del proyecto compartido.
//    Las cookies se nombran por visión (MVC) porque ignoran el puerto.
// AddAppOptions va primero: liga la sección Tienda a TiendaConfig y valida al
// arrancar que el nombre no esté vacío (tarea 12, punto 20).
builder.Services
    .AddAppOptions(builder.Configuration)
    .AddDatabase()
    .AddServices()
    .AddCaching()
    .AddResponseCompressionConfig()
    .AddOutputCacheConfig()
    .AddSessionState(".AspNetCore.Session.Mvc")
    .AddIdentityCookies("MVC");

// Localización compartida: español, inglés estadounidense y japonés.
builder.Services.AddAppLocalization();
builder.Services.Configure<MvcDataAnnotationsLocalizationOptions>(opciones =>
    opciones.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(FunkoApp.Mvc.SharedResource)));

var app = builder.Build();

// 3) La base de datos se crea y se siembra aquí, no en un migrador aparte.
await app.InitializeDatabaseAsync(app.Environment.IsDevelopment());

if (!app.Environment.IsDevelopment())
{
    // La vista de error vive en Views/Shared/Error.cshtml y se sirve desde Funkos/Error.
    // En Development un error sin controlar muestra la página del desarrollador.
    app.UseExceptionHandler("/Funkos/Error");
    app.UseHsts();

    // Lo que solo tiene sentido en producción (punto 20.1.3): también se redirige a HTTPS.
    app.UseHttpsRedirection();
}

app.UseResponseCompressionConfig();

// La cultura se determina antes de servir archivos y ejecutar endpoints.
app.UseAppLocalization();
app.UseStaticFiles();
app.UseRouting();

// La sesión va después del enrutador: es la que entrega la cesta a cada página.
app.UseSession();

// La identidad va después del enrutador: la cookie de acceso monta el
// ClaimsPrincipal de esta petición y la autorización decide con él si la
// página se sirve o se manda al visitante al acceso.
app.UseAuthentication();
app.UseAuthorization();

// Caché HTTP: se activa después de autenticación y autorización.
app.UseOutputCacheConfig();

// Cabeceras de seguridad (punto 15.6) y límite de peticiones (punto 15.7): van antes de
// los endpoints para que las respuestas de error lleven las cabeceras y para que una
// petición bloqueada con 429 ni siquiera llegue a ejecutar la página o la acción.
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<RateLimitMiddleware>();

// Ruta por convención: Index, Alta, Datos y Error responden aquí.
// Detalle no: su acción lleva [HttpGet("funkos/{id:int}")] y solo escucha ahí.
app.MapControllerRoute(
    name: "porDefecto",
    pattern: "{controller=Funkos}/{action=Index}/{id?}");

// Endpoint JSON público compartido para comprobar Output Cache y Response Caching.
app.MapPublicCatalogEndpoint();

// Sondeo de salud para orquestadores y servicios como Render (punto 25.3.3).
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

app.Run();
