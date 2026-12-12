using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-002 Administrar cuentas · HU-003 Controlar permisos. Solo el propietario (HU-002 esc. 3).</summary>
[Authorize(Policy = "Propietario")]
public class CuentasController : BaseController
{
    public CuentasController(IAlmacen db) : base(db) { }

    public IActionResult Index() => View(Db.Cuentas.OrderByDescending(c => c.Activa).ThenBy(c => c.Nombre).ToList());

    public IActionResult Crear() => View(new CuentaVm());

    [HttpPost]
    public IActionResult Crear(CuentaVm vm)
    {
        if (Db.Cuentas.Any(c => c.Identificacion == vm.Identificacion.Trim()))
            ModelState.AddModelError(nameof(vm.Identificacion), "Ya existe una cuenta con esa identificación.");
        if (Db.Cuentas.Any(c => c.Correo.Equals(vm.Correo.Trim(), StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError(nameof(vm.Correo), "Ya existe una cuenta con ese correo.");
        if (!ModelState.IsValid) return View(vm);

        var c = new Cuenta
        {
            Id = Db.SiguienteId(Db.Cuentas, x => x.Id), Identificacion = vm.Identificacion.Trim(), Nombre = vm.Nombre.Trim(),
            Correo = vm.Correo.Trim(), Rol = vm.Rol, Contrasena = vm.Contrasena,
            PuedeRegistrar = vm.Rol != Rol.ResponsableTecnico, PuedeEditarPaginaPublica = vm.Rol == Rol.Propietario
        };
        Db.Cuentas.Add(c);
        Auditar("Cuenta", "Alta de cuenta", c.Correo, $"Rol {c.Rol}");
        Exito($"Se creó la cuenta de {c.Nombre} con el rol {c.Rol}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult CambiarEstado(int id)
    {
        var c = Db.Cuentas.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Id == CuentaId) { Error("No puede desactivar su propia cuenta."); return RedirectToAction(nameof(Index)); }
        c.Activa = !c.Activa;
        // HU-002 esc. 2: baja lógica, la referencia histórica se conserva
        Auditar("Cuenta", c.Activa ? "Reactivación" : "Desactivación (baja lógica)", c.Correo);
        Exito(c.Activa ? $"La cuenta de {c.Nombre} quedó activa." : $"La cuenta de {c.Nombre} quedó inactiva. Sus movimientos históricos se conservan.");
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Permisos(int id)
    {
        var c = Db.Cuentas.FirstOrDefault(x => x.Id == id);
        return c is null ? NotFound() : View(c);
    }

    [HttpPost]
    public IActionResult Permisos(int id, bool puedeRegistrar, bool puedeEditarPaginaPublica)
    {
        var c = Db.Cuentas.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Rol == Rol.Propietario) { Error("Los permisos del propietario no se pueden reducir."); return RedirectToAction(nameof(Index)); }
        var antes = c.PuedeEditarPaginaPublica;
        c.PuedeRegistrar = puedeRegistrar;
        c.PuedeEditarPaginaPublica = puedeEditarPaginaPublica;
        if (antes != puedeEditarPaginaPublica)
            Auditar("Permiso", puedeEditarPaginaPublica ? "Delegación de edición pública" : "Revocación de edición pública", c.Correo);
        Auditar("Permiso", "Actualización de permisos", c.Correo, $"Registro={puedeRegistrar}; Página pública={puedeEditarPaginaPublica}");
        Exito($"Permisos de {c.Nombre} actualizados.");
        return RedirectToAction(nameof(Index));
    }
}
