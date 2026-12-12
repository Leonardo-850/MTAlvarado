using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-001 Iniciar y cerrar sesión · HU-004 Recuperar acceso.</summary>
public class CuentaController : BaseController
{
    // Códigos de verificación de un solo uso (demostración; en producción los emite Identity)
    private static readonly Dictionary<string, (string Codigo, DateTime Expira, bool Usado)> Codigos = new();

    public CuentaController(IAlmacen db) : base(db) { }

    [AllowAnonymous]
    public IActionResult IniciarSesion(string? returnUrl = null) =>
        View(new LoginVm { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> IniciarSesion(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var cuenta = Db.Cuentas.FirstOrDefault(c =>
            c.Correo.Equals(vm.Correo.Trim(), StringComparison.OrdinalIgnoreCase) && c.Contrasena == vm.Contrasena);

        // HU-001 esc. 2: mismo mensaje para cuenta inexistente, inactiva o contraseña incorrecta
        if (cuenta is null || !cuenta.Activa)
        {
            ModelState.AddModelError("", "No fue posible iniciar sesión. Revise sus credenciales.");
            return View(vm);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, cuenta.Id.ToString()),
            new(ClaimTypes.Name, cuenta.Nombre),
            new(ClaimTypes.Email, cuenta.Correo),
            new(ClaimTypes.Role, cuenta.Rol.ToString())
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        Db.Auditar(cuenta.Nombre, "Sesión", "Inicio de sesión", cuenta.Correo);

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return Redirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Panel");
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> CerrarSesion()
    {
        Auditar("Sesión", "Cierre de sesión", Usuario);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Exito"] = "La sesión se cerró correctamente.";
        return RedirectToAction(nameof(IniciarSesion));
    }

    [AllowAnonymous]
    public IActionResult Recuperar() => View(new RecuperarVm());

    [AllowAnonymous, HttpPost]
    public IActionResult Recuperar(RecuperarVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var cuenta = Db.Cuentas.FirstOrDefault(c => c.Correo.Equals(vm.Correo.Trim(), StringComparison.OrdinalIgnoreCase) && c.Activa);
        if (cuenta is not null)
        {
            var codigo = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
            Codigos[cuenta.Correo] = (codigo, DateTime.Now.AddMinutes(15), false);
            // Solo para la demostración se muestra el código; en producción se envía por correo.
            TempData["CodigoDemo"] = codigo;
        }
        // HU-004 esc. 1: el mensaje es el mismo exista o no la cuenta
        TempData["Exito"] = "Si el correo está registrado, recibirá instrucciones para restablecer el acceso.";
        return RedirectToAction(nameof(Restablecer), new { correo = vm.Correo });
    }

    [AllowAnonymous]
    public IActionResult Restablecer(string? correo) => View(new RestablecerVm { Correo = correo ?? "" });

    [AllowAnonymous, HttpPost]
    public IActionResult Restablecer(RestablecerVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        if (!Codigos.TryGetValue(vm.Correo, out var c) || c.Usado || c.Expira < DateTime.Now || c.Codigo != vm.Codigo)
        {
            // HU-004 esc. 3
            ModelState.AddModelError("", "El código no es válido, expiró o ya fue utilizado. Puede solicitar uno nuevo.");
            return View(vm);
        }
        var cuenta = Db.Cuentas.First(x => x.Correo == vm.Correo);
        cuenta.Contrasena = vm.NuevaContrasena;
        Codigos[vm.Correo] = c with { Usado = true };
        Db.Auditar(cuenta.Nombre, "Cuenta", "Restablecimiento de contraseña", cuenta.Correo);
        TempData["Exito"] = "La contraseña se actualizó. Ya puede iniciar sesión.";
        return RedirectToAction(nameof(IniciarSesion));
    }

    [AllowAnonymous]
    public IActionResult AccesoDenegado() => View();
}
