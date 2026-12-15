using FunkoApp.Shared.Data.Seed;
using FunkoApp.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FunkoApp.Mvc.Controllers;

/// <summary>
/// Cuentas de la tienda con Identity (visión MVC): alta, acceso, salida y acceso denegado.
/// Responde en las mismas URLs /Account/... que espera la cookie de identidad (LoginPath
/// y AccessDeniedPath de AuthenticationConfig), como en la visión Razor Pages.
/// </summary>
/// <param name="usuarios">Gestor de usuarios de Identity.</param>
/// <param name="signInManager">Gestor de accesos de Identity.</param>
[Route("Account/[action]")]
public class CuentaController(
    UserManager<AppUser> usuarios,
    SignInManager<AppUser> signInManager) : Controller
{
    /// <summary>Pinta el formulario de acceso.</summary>
    /// <returns>La vista Login.</returns>
    [HttpGet]
    public IActionResult Login() => View();

    /// <summary>
    /// Recibe el formulario de acceso. PasswordSignInAsync comprueba el hash de la clave
    /// contra la base y, si coincide, escribe la cookie de identidad.
    /// </summary>
    /// <param name="email">Correo de la cuenta.</param>
    /// <param name="password">Clave de la cuenta.</param>
    /// <param name="rememberMe">Si la cookie debe sobrevivir al cerrar el navegador.</param>
    /// <returns>302 al listado, o la misma vista con el error.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, bool rememberMe)
    {
        var resultado = await signInManager.PasswordSignInAsync(
            email, password, rememberMe, lockoutOnFailure: false);

        if (resultado.Succeeded)
        {
            return RedirectToAction("Index", "Funkos");
        }

        // Un solo mensaje para correo y clave: decir cuál de los dos falló ayudaría a
        // un atacante a adivinar correos válidos.
        ViewData["Error"] = "El correo o la clave no son correctos";
        return View();
    }

    /// <summary>Pinta el formulario de alta.</summary>
    /// <returns>La vista Registro.</returns>
    [HttpGet]
    public IActionResult Registro() => View();

    /// <summary>
    /// Recibe el formulario de alta: crea la cuenta y entra con ella (patrón PRG).
    /// La política de claves de Identity rechaza las claves flojas.
    /// </summary>
    /// <param name="email">Correo de la cuenta nueva.</param>
    /// <param name="password">Clave de la cuenta nueva.</param>
    /// <param name="password2">Repeticón de la clave.</param>
    /// <returns>302 al listado, o la misma vista con el error.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registro(string email, string password, string password2)
    {
        if (password != password2)
        {
            ViewData["Error"] = "Las dos claves no coinciden";
            return View();
        }

        var usuario = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
        var resultado = await usuarios.CreateAsync(usuario, password);

        if (!resultado.Succeeded)
        {
            ViewData["Error"] = string.Join(" ", resultado.Errors.Select(e => e.Description));
            return View();
        }

        // Alta y acceso juntos: el alta de la tienda ya deja entrar a su dueño.
        await signInManager.SignInAsync(usuario, isPersistent: false);
        TempData["Success"] = "Cuenta creada. ¡Bienvenido a FunkoVerse!";
        return RedirectToAction("Index", "Funkos");
    }

    /// <summary>
    /// Cierre de sesión: borra la identidad y vuelve al catálogo. Es un POST con su
    /// token (punto 15.4): un GET no debe cerrar nada, porque cualquier página ajena
    /// podría desconectar al visitante con un enlace.
    /// </summary>
    /// <returns>302 al listado.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Salir()
    {
        await signInManager.SignOutAsync();

        // La sesión de la aplicación (la cesta) es otra cosa, así que se vacía aparte:
        // quien se va deja la cesta vacía para la siguiente visita del mismo navegador
        // (punto 18.5, ejemplo 06-ProductosIdentity).
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Funkos");
    }

    /// <summary>
    /// Mi zona de la tienda: el perfil de quien se ha identificado (el correo con el
    /// que entró) y el cambio de contraseña, con Identity. Protegida con [Authorize]:
    /// sin identidad, el visitante aterriza en el acceso (apartado 19).
    /// </summary>
    /// <returns>La vista MiCuenta, o 302 al acceso.</returns>
    [HttpGet("/Account/MiCuenta")]
    [Authorize]
    public async Task<IActionResult> MiCuenta()
    {
        var usuario = await usuarios.GetUserAsync(User);

        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View();
    }

    /// <summary>
    /// Cambia la contraseña de la cuenta conectada (patrón PRG).
    /// La política de claves de Identity vuelve a aplicarse aquí: una clave floja
    /// llega como error de la cuenta y se pinta en el formulario.
    /// </summary>
    /// <param name="claveActual">Contraseña actual, para comprobar que quien cambia es su dueño.</param>
    /// <param name="claveNueva">Contraseña nueva.</param>
    /// <param name="claveNueva2">Repeticón de la contraseña nueva.</param>
    /// <returns>La vista con el error, o 302 a Mi zona con el éxito.</returns>
    [HttpPost("/Account/CambiarClave")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarClave(string claveActual, string claveNueva, string claveNueva2)
    {
        var usuario = await usuarios.GetUserAsync(User);

        if (usuario is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (claveNueva != claveNueva2)
        {
            ViewData["Error"] = "Las dos claves nuevas no coinciden";
            return View(nameof(MiCuenta));
        }

        var resultado = await usuarios.ChangePasswordAsync(usuario, claveActual, claveNueva);

        if (!resultado.Succeeded)
        {
            ViewData["Error"] = string.Join(" ", resultado.Errors.Select(e => e.Description));
            return View(nameof(MiCuenta));
        }

        // La clave cambió el sello de la cuenta: se refresca la cookie para que la
        // identidad siga en regla hasta cerrar la sesión.
        await signInManager.RefreshSignInAsync(usuario);
        TempData["Success"] = "Contraseña cambiada correctamente.";
        return RedirectToAction(nameof(MiCuenta));
    }

    /// <summary>La página de acceso denegado: aquí aterriza el Forbid de la zona de gestión.</summary>
    /// <returns>La vista AccessDenied.</returns>
    [HttpGet]
    public IActionResult AccessDenied() => View();
}
