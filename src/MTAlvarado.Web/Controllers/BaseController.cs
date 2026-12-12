using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;

namespace MTAlvarado.Web.Controllers;

/// <summary>Funciones comunes de los controladores: usuario actual, mensajes y bitácora.</summary>
public abstract class BaseController : Controller
{
    protected readonly IAlmacen Db;
    protected BaseController(IAlmacen db) => Db = db;

    protected string Usuario => User.Identity?.Name ?? "Anónimo";
    protected bool EsPropietario => User.IsInRole(nameof(Rol.Propietario));
    protected int CuentaId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    protected Cuenta? CuentaActual => Db.Cuentas.FirstOrDefault(c => c.Id == CuentaId);

    protected void Exito(string mensaje) => TempData["Exito"] = mensaje;
    protected void Error(string mensaje) => TempData["Error"] = mensaje;
    protected void Aviso(string mensaje) => TempData["Aviso"] = mensaje;

    protected void Auditar(string entidad, string accion, string referencia, string detalle = "") =>
        Db.Auditar(Usuario, entidad, accion, referencia, detalle);

    /// <summary>HU-003: la secretaria solo registra si el propietario le mantiene el permiso de registro.</summary>
    protected IActionResult? ExigirPermisoRegistro()
    {
        if (EsPropietario || CuentaActual?.PuedeRegistrar == true) return null;
        return RedirectToAction("AccesoDenegado", "Cuenta");
    }

    protected static DateOnly LunesDe(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
    protected static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);
}
