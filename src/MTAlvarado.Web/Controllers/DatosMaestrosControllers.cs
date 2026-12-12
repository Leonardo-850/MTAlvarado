using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-005 Registrar empleados.</summary>
[Authorize(Policy = "Registro")]
public class EmpleadosController : BaseController
{
    public EmpleadosController(IAlmacen db) : base(db) { }

    public IActionResult Index(string? q)
    {
        var lista = Db.Empleados.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(q))
            lista = lista.Where(e => e.Nombre.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Identificacion.Contains(q));
        ViewBag.Q = q;
        return View(lista.OrderByDescending(e => e.Activo).ThenBy(e => e.Nombre).ToList());
    }

    [Authorize(Policy = "Propietario")]
    public IActionResult Crear() { CargarEquipos(); return View("Formulario", new EmpleadoVm()); }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Crear(EmpleadoVm vm)
    {
        // HU-005 esc. 2: identificación única
        if (Db.Empleados.Any(e => e.Identificacion == vm.Identificacion.Trim()))
            ModelState.AddModelError(nameof(vm.Identificacion), "Ya existe un empleado con esa identificación.");
        if (!ModelState.IsValid) { CargarEquipos(); return View("Formulario", vm); }

        var e = new Empleado
        {
            Id = Db.SiguienteId(Db.Empleados, x => x.Id), Identificacion = vm.Identificacion.Trim(), Nombre = vm.Nombre.Trim(),
            Telefono = vm.Telefono, Puesto = vm.Puesto, EquipoHabitual = vm.EquipoHabitual,
            SalarioBaseSemanal = vm.SalarioBaseSemanal, JornadaSemanalHoras = vm.JornadaSemanalHoras
        };
        e.HistorialSalarial.Add(new VigenciaSalarial(vm.VigenteDesde, vm.SalarioBaseSemanal));
        Db.Empleados.Add(e);
        Auditar("Empleado", "Alta de empleado", e.Identificacion, e.Nombre);
        Exito($"Empleado {e.Nombre} registrado con salario y jornada vigentes.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Propietario")]
    public IActionResult Editar(int id)
    {
        var e = Db.Empleados.FirstOrDefault(x => x.Id == id);
        if (e is null) return NotFound();
        CargarEquipos();
        ViewBag.Historial = e.HistorialSalarial;
        return View("Formulario", new EmpleadoVm
        {
            Id = e.Id, Identificacion = e.Identificacion, Nombre = e.Nombre, Telefono = e.Telefono, Puesto = e.Puesto,
            EquipoHabitual = e.EquipoHabitual, SalarioBaseSemanal = e.SalarioBaseSemanal, JornadaSemanalHoras = e.JornadaSemanalHoras, Activo = e.Activo
        });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Editar(EmpleadoVm vm)
    {
        var e = Db.Empleados.FirstOrDefault(x => x.Id == vm.Id);
        if (e is null) return NotFound();
        if (Db.Empleados.Any(x => x.Id != vm.Id && x.Identificacion == vm.Identificacion.Trim()))
            ModelState.AddModelError(nameof(vm.Identificacion), "Ya existe un empleado con esa identificación.");
        if (!ModelState.IsValid) { CargarEquipos(); ViewBag.Historial = e.HistorialSalarial; return View("Formulario", vm); }

        e.Nombre = vm.Nombre; e.Telefono = vm.Telefono; e.Puesto = vm.Puesto; e.EquipoHabitual = vm.EquipoHabitual;
        e.JornadaSemanalHoras = vm.JornadaSemanalHoras; e.Activo = vm.Activo;
        if (vm.SalarioBaseSemanal != e.SalarioBaseSemanal)
        {
            // HU-005 esc. 3: el cambio rige desde su vigencia; los pagos anteriores no se recalculan
            e.HistorialSalarial.Add(new VigenciaSalarial(vm.VigenteDesde, vm.SalarioBaseSemanal));
            Auditar("Empleado", "Cambio salarial", e.Identificacion, $"{e.SalarioBaseSemanal:N0} → {vm.SalarioBaseSemanal:N0} desde {vm.VigenteDesde:dd/MM/yyyy}");
            e.SalarioBaseSemanal = vm.SalarioBaseSemanal;
        }
        Auditar("Empleado", "Actualización de datos", e.Identificacion);
        Exito("Datos del empleado actualizados. Los pagos ya cerrados conservan el salario aplicado.");
        return RedirectToAction(nameof(Index));
    }

    private void CargarEquipos() => ViewBag.Equipos = Db.Equipos.Select(x => x.Codigo).ToList();
}

/// <summary>HU-006 Registrar clientes y proveedores.</summary>
[Authorize(Policy = "Registro")]
public class TercerosController : BaseController
{
    public TercerosController(IAlmacen db) : base(db) { }

    public IActionResult Index(TipoTercero tipo = TipoTercero.Cliente)
    {
        ViewBag.Tipo = tipo;
        ViewBag.ProyectosPorCliente = Db.Proyectos.GroupBy(p => p.ClienteId).ToDictionary(g => g.Key, g => g.Count());
        return View(Db.Terceros.Where(t => t.Tipo == tipo).OrderByDescending(t => t.Activo).ThenBy(t => t.Nombre).ToList());
    }

    public IActionResult Crear(TipoTercero tipo = TipoTercero.Cliente) => ExigirPermisoRegistro() ?? View(new TerceroVm { Tipo = tipo });

    [HttpPost]
    public IActionResult Crear(TerceroVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        if (Db.Terceros.Any(t => t.Tipo == vm.Tipo && t.Identificacion == vm.Identificacion.Trim()))
            ModelState.AddModelError(nameof(vm.Identificacion), "Ya existe un registro con esa identificación.");
        if (!ModelState.IsValid) return View(vm);
        var t = new Tercero
        {
            Id = Db.SiguienteId(Db.Terceros, x => x.Id), Tipo = vm.Tipo, Identificacion = vm.Identificacion.Trim(), Nombre = vm.Nombre.Trim(),
            Telefono = vm.Telefono, Correo = vm.Correo, Direccion = vm.Direccion, CodigoActividad = vm.CodigoActividad
        };
        Db.Terceros.Add(t);
        Auditar(vm.Tipo.ToString(), "Alta", t.Identificacion, t.Nombre);
        Exito($"{(t.Tipo == TipoTercero.Cliente ? "Cliente" : "Proveedor")} {t.Nombre} registrado. Ya puede seleccionarse en los módulos relacionados.");
        return RedirectToAction(nameof(Index), new { tipo = t.Tipo });
    }

    public IActionResult Editar(int id)
    {
        var t = Db.Terceros.FirstOrDefault(x => x.Id == id);
        if (t is null) return NotFound();
        ViewBag.Id = id;
        return View("Crear", new TerceroVm { Tipo = t.Tipo, Identificacion = t.Identificacion, Nombre = t.Nombre, Telefono = t.Telefono, Correo = t.Correo, Direccion = t.Direccion, CodigoActividad = t.CodigoActividad });
    }

    [HttpPost]
    public IActionResult Editar(int id, TerceroVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        var t = Db.Terceros.FirstOrDefault(x => x.Id == id);
        if (t is null) return NotFound();
        if (!ModelState.IsValid) { ViewBag.Id = id; return View("Crear", vm); }
        t.Nombre = vm.Nombre; t.Telefono = vm.Telefono; t.Correo = vm.Correo; t.Direccion = vm.Direccion; t.CodigoActividad = vm.CodigoActividad;
        Auditar(t.Tipo.ToString(), "Actualización", t.Identificacion);
        Exito("Datos actualizados.");
        return RedirectToAction(nameof(Index), new { tipo = t.Tipo });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult CambiarEstado(int id)
    {
        var t = Db.Terceros.FirstOrDefault(x => x.Id == id);
        if (t is null) return NotFound();
        t.Activo = !t.Activo;
        // HU-006 esc. 3: se conserva para consulta histórica y se evita en nuevas asociaciones
        Auditar(t.Tipo.ToString(), t.Activo ? "Reactivación" : "Desactivación", t.Identificacion);
        Exito(t.Activo ? $"{t.Nombre} está activo." : $"{t.Nombre} quedó inactivo: se conserva su historial y no aparecerá en nuevos registros.");
        return RedirectToAction(nameof(Index), new { tipo = t.Tipo });
    }
}

/// <summary>HU-007 Mantener equipos y tarifas.</summary>
[Authorize(Policy = "Registro")]
public class EquiposController : BaseController
{
    public EquiposController(IAlmacen db) : base(db) { }

    public IActionResult Index() => View(Db.Equipos.OrderBy(e => e.Codigo).ToList());

    [Authorize(Policy = "Propietario")]
    public IActionResult Crear() => View(new EquipoVm());

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Crear(EquipoVm vm)
    {
        if (Db.Equipos.Any(e => e.Codigo.Equals(vm.Codigo.Trim(), StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError(nameof(vm.Codigo), "El código del equipo ya existe.");
        if (!ModelState.IsValid) return View(vm);
        var e = new Equipo { Id = Db.SiguienteId(Db.Equipos, x => x.Id), Codigo = vm.Codigo.Trim().ToUpperInvariant(), Descripcion = vm.Descripcion, Tipo = vm.Tipo, TarifaHora = vm.TarifaHora };
        e.HistorialTarifas.Add(new VigenciaTarifa(Hoy, vm.TarifaHora));
        Db.Equipos.Add(e);
        Auditar("Equipo", "Alta de equipo", e.Codigo, $"Tarifa {vm.TarifaHora:N0}/h");
        Exito($"Equipo {e.Codigo} habilitado para asignación.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult CambiarTarifa(int id, decimal tarifa, DateOnly desde)
    {
        var e = Db.Equipos.FirstOrDefault(x => x.Id == id);
        if (e is null) return NotFound();
        if (tarifa <= 0) { Error("La tarifa debe ser mayor que cero."); return RedirectToAction(nameof(Index)); }
        // HU-007 esc. 3: los cargos previos conservan su precio unitario
        e.HistorialTarifas.Add(new VigenciaTarifa(desde, tarifa));
        Auditar("Tarifa", "Cambio de tarifa", e.Codigo, $"{e.TarifaHora:N0} → {tarifa:N0} desde {desde:dd/MM/yyyy}");
        e.TarifaHora = tarifa;
        Exito($"Nueva tarifa de {e.Codigo} vigente desde {desde:dd/MM/yyyy}. Los cargos históricos conservan su valor.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult CambiarEstado(int id)
    {
        var e = Db.Equipos.FirstOrDefault(x => x.Id == id);
        if (e is null) return NotFound();
        e.Operativo = !e.Operativo;
        Auditar("Equipo", e.Operativo ? "Marcado operativo" : "Marcado no operativo", e.Codigo);
        Exito(e.Operativo ? $"{e.Codigo} disponible para asignación." : $"{e.Codigo} no podrá asignarse a nuevos trabajos.");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>HU-008 Mantener materiales y transporte.</summary>
[Authorize(Policy = "Registro")]
public class TarifasController : BaseController
{
    public TarifasController(IAlmacen db) : base(db) { }

    public IActionResult Index()
    {
        ViewBag.Transporte = Db.Transporte;
        return View(Db.Materiales.OrderBy(m => m.Material).ToList());
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult GuardarMaterial(int id, string material, decimal precio)
    {
        if (string.IsNullOrWhiteSpace(material)) { Error("Indique el nombre del material."); return RedirectToAction(nameof(Index)); }
        // HU-008 esc. 3
        if (precio < 0) { Error("El precio del material no puede ser negativo. Revise el campo «Precio por m³»."); return RedirectToAction(nameof(Index)); }
        var m = Db.Materiales.FirstOrDefault(x => x.Id == id);
        if (m is null)
        {
            m = new PrecioMaterial { Id = Db.SiguienteId(Db.Materiales, x => x.Id), Material = material.Trim() };
            Db.Materiales.Add(m);
        }
        m.PrecioUnidad = precio; m.VigenteDesde = Hoy;
        Auditar("Tarifa", "Precio de material", m.Material, $"{precio:N0} por m³");
        Exito($"Precio de {m.Material} guardado.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult GuardarTransporte(decimal porKilometro)
    {
        if (porKilometro < 0) { Error("La tarifa por kilómetro no puede ser negativa."); return RedirectToAction(nameof(Index)); }
        Db.Transporte.PorKilometro = porKilometro; Db.Transporte.VigenteDesde = Hoy;
        Auditar("Tarifa", "Tarifa de transporte", "km", $"{porKilometro:N0} por km");
        Exito("Tarifa de transporte guardada.");
        return RedirectToAction(nameof(Index));
    }
}
