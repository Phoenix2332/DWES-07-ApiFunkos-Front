using FunkoApp.Shared.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FunkoApp.RazorPages.Pages.Account;

/// <summary>
/// Cierre de sesión: borra la identidad del visitante.
/// Es un POST con su token (punto 15.4): un GET no debe cerrar nada, porque cualquier
/// página ajena podría desconectar al visitante con un enlace.
/// SignOutAsync elimina la cookie de identidad; la sesión de la aplicación (la cesta)
/// se vacía aparte (punto 18.5). La página redirige a la portada.
/// </summary>
/// <param name="signInManager">Gestor de accesos de Identity.</param>
public sealed class SalirModel(SignInManager<AppUser> signInManager) : PageModel
{
    /// <summary>
    /// Handler que responde al POST de salida: borra la identidad, vacía la sesión del
    /// visitante y vuelve a la portada.
    /// </summary>
    /// <returns>302 a la portada.</returns>
    public async Task<IActionResult> OnPostAsync()
    {
        await signInManager.SignOutAsync();

        // La cesta y el contador del visitante, fuera: quien se va no deja su recuerdo
        // al siguiente usuario del mismo navegador (punto 18.5).
        HttpContext.Session.Clear();
        return RedirectToPage("/Index");
    }
}
