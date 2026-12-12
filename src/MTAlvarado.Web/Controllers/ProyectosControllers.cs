using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-009 Registrar proyectos · HU-012 Cerrar proyectos.</summary>
[Authorize(Policy = "Registro")]
public class ProyectosController : BaseController
{
    public ProyectosController(IAlmacen db) : base(db) { }

    public IActionResult Index(int? clienteId, EstadoProyecto? estado)
    {
        var q = Db.Proyectos.AsEnumerable();
        if (clienteId is > 0) q = q.Where(p => p.ClienteId == clienteId);
        if (estado is not null) q = q.Where(p => p.Estado == estado);
        ViewBag.Clientes = Db.Terceros.Where(t => t.Tipo == TipoTercero.Cliente).ToList();
        ViewBag.ClienteId = clienteId; ViewBag.Estado = estado;
        ViewBag.Saldos = Db.Proyectos.ToDictionary(p => p.Id, p => SaldoProyecto(p.Id));
        return View(q.OrderByDescending(p => p.Id).ToList());
    }

    public IActionResult Crear()
    {
        ViewBag.Clientes = Db.Terceros.Where(t => t.Tipo == TipoTercero.Cliente && t.Activo).ToList();
        return ExigirPermisoRegistro() ?? View(new ProyectoVm());
    }

    [HttpPost]
    public IActionResult Crear(ProyectoVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        var cliente = Db.Terceros.FirstOrDefault(t => t.Id == vm.ClienteId && t.Tipo == TipoTercero.Cliente);
        if (vm.ClienteId > 0 && (cliente is null || !cliente.Activo))
            ModelState.AddModelError(nameof(vm.ClienteId), "El cliente debe estar activo.");
        if (!ModelState.IsValid)
        {
            ViewBag.Clientes = Db.Terceros.Where(t => t.Tipo == TipoTercero.Cliente && t.Activo).ToList();
            return View(vm);
        }
        var anio = vm.Inicio.Year;
        var consecutivo = Db.Proyectos.Count(p => p.Codigo.StartsWith($"PRY-{anio}-")) + 1;
        var p = new Proyecto
        {
            Id = Db.SiguienteId(Db.Proyectos, x => x.Id), Codigo = $"PRY-{anio}-{consecutivo:000}", Nombre = vm.Nombre.Trim(),
            ClienteId = vm.ClienteId, Ubicacion = vm.Ubicacion.Trim(), Inicio = vm.Inicio
        };
        Db.Proyectos.Add(p);
        Auditar("Proyecto", "Alta de proyecto", p.Codigo, p.Nombre);
        Exito($"Proyecto creado con el código {p.Codigo}.");
        return RedirectToAction(nameof(Detalle), new { id = p.Id });
    }

    public IActionResult Detalle(int id, string pestana = "resumen")
    {
        var p = Db.Proyectos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        ViewBag.Pestana = pestana;
        ViewBag.Cliente = Db.Cliente(p.ClienteId);
        // HU-009 esc. 2: solo los movimientos del proyecto seleccionado
        ViewBag.Asignaciones = Db.Asignaciones.Where(a => a.ProyectoId == id).OrderByDescending(a => a.Desde).ToList();
        ViewBag.Reportes = Db.Reportes.Where(r => r.ProyectoId == id).OrderByDescending(r => r.Fecha).ToList();
        ViewBag.Cargos = Db.Cargos.Where(c => c.ProyectoId == id).OrderByDescending(c => c.Fecha).ToList();
        ViewBag.Comprobantes = Db.Comprobantes.Where(c => c.ProyectoId == id).ToList();
        ViewBag.Creditos = Db.Creditos.Where(c => c.ProyectoId == id).ToList();
        ViewBag.Saldo = SaldoProyecto(id);
        ViewBag.NombresEquipo = Db.Equipos.ToDictionary(e => e.Id, e => e.Codigo);
        ViewBag.NombresEmpleado = Db.Empleados.ToDictionary(e => e.Id, e => e.Nombre);
        return View(p);
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Cerrar(int id)
    {
        var p = Db.Proyectos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        // HU-012 esc. 2: identificar pendientes antes de cerrar
        var pendientes = Db.Reportes.Where(r => r.ProyectoId == id && r.Estado != EstadoReporte.Aprobado).ToList();
        var sinCargo = Db.Reportes.Where(r => r.ProyectoId == id && r.Estado == EstadoReporte.Aprobado && !Db.Cargos.Any(c => c.ReporteId == r.Id)).ToList();
        if (pendientes.Count > 0 || sinCargo.Count > 0)
        {
            var detalle = string.Join(", ", pendientes.Select(r => $"{r.Talonario}-{r.Folio} ({(r.Estado == EstadoReporte.Devuelto ? "devuelto" : "pendiente de revisión")})")
                .Concat(sinCargo.Select(r => $"{r.Talonario}-{r.Folio} (aprobado sin cargo calculado)")));
            Error($"El proyecto tiene pendientes antes del cierre: {detalle}.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        p.Estado = EstadoProyecto.Cerrado;
        p.CerradoEl = DateTime.Now;
        // Libera las asignaciones futuras (HU-012 esc. 1)
        foreach (var a in Db.Asignaciones.Where(a => a.ProyectoId == id && a.Desde > DateTime.Now)) a.Vigente = false;
        Auditar("Proyecto", "Cierre de proyecto", p.Codigo);
        var saldo = SaldoProyecto(id);
        Exito(saldo > 0
            ? $"Proyecto cerrado. Se generó el consolidado final; la cuenta por cobrar de {Infraestructura.Formato.Colones(saldo)} sigue visible."
            : "Proyecto cerrado y consolidado final generado.");
        return RedirectToAction("Consolidado", "Cargos", new { proyectoId = id });
    }

    private decimal SaldoProyecto(int proyectoId)
    {
        var cargos = Db.Cargos.Where(c => c.ProyectoId == proyectoId).Sum(c => c.Monto);
        var iva = Db.Comprobantes.Where(c => c.ProyectoId == proyectoId && c.Estado != EstadoComprobante.Rechazado).Sum(c => c.Iva);
        var abonos = Db.Creditos.Where(c => c.ProyectoId == proyectoId).SelectMany(c => c.Abonos).Where(a => !a.Revertido).Sum(a => a.Monto);
        return cargos + iva - abonos;
    }
}

/// <summary>HU-010 Asignar maquinaria y operador · HU-011 Reasignar operadores.</summary>
[Authorize(Policy = "Registro")]
public class AsignacionesController : BaseController
{
    private static readonly object Candado = new();
    public AsignacionesController(IAlmacen db) : base(db) { }

    public IActionResult Index(int? equipoId)
    {
        var q = Db.Asignaciones.Where(a => a.Vigente);
        if (equipoId is > 0) q = q.Where(a => a.EquipoId == equipoId);
        ViewBag.EquipoId = equipoId;
        CargarListas();
        return View(q.OrderBy(a => a.Desde).ToList());
    }

    [Authorize(Policy = "Propietario")]
    public IActionResult Crear() { CargarListas(); return View(new AsignacionVm()); }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Crear(AsignacionVm vm)
    {
        if (vm.Hasta <= vm.Desde) ModelState.AddModelError(nameof(vm.Hasta), "El final debe ser posterior al inicio.");
        var equipo = Db.Equipo(vm.EquipoId);
        // HU-007 esc. 2: un equipo no operativo no se asigna
        if (equipo is { Operativo: false }) ModelState.AddModelError(nameof(vm.EquipoId), $"El equipo {equipo.Codigo} no está operativo.");
        var proyecto = Db.Proyecto(vm.ProyectoId);
        if (proyecto is { Estado: EstadoProyecto.Cerrado }) ModelState.AddModelError(nameof(vm.ProyectoId), "El proyecto está cerrado.");

        if (ModelState.IsValid)
        {
            // HU-010 esc. 3: la verificación y el guardado son atómicos; solo una solicitud gana
            lock (Candado)
            {
                var choque = Db.Asignaciones.FirstOrDefault(a => a.Vigente && a.EquipoId == vm.EquipoId && Calculos.SeSolapan(a.Desde, a.Hasta, vm.Desde, vm.Hasta));
                if (choque is not null)
                {
                    // HU-010 esc. 2: rechazar e identificar la asignación existente
                    ModelState.AddModelError("", $"Conflicto: {equipo!.Codigo} ya está asignado al proyecto {Db.Proyecto(choque.ProyectoId)!.Codigo} " +
                        $"del {choque.Desde:dd/MM/yyyy HH:mm} al {choque.Hasta:dd/MM/yyyy HH:mm} (asignación #{choque.Id}).");
                }
                var choqueOp = Db.Asignaciones.FirstOrDefault(a => a.Vigente && a.OperadorId == vm.OperadorId && Calculos.SeSolapan(a.Desde, a.Hasta, vm.Desde, vm.Hasta));
                if (choque is null && choqueOp is not null)
                    ModelState.AddModelError("", $"El operador {Db.Empleado(vm.OperadorId)!.Nombre} ya tiene la asignación #{choqueOp.Id} en ese intervalo.");

                if (ModelState.IsValid)
                {
                    var a = new Asignacion { Id = Db.SiguienteId(Db.Asignaciones, x => x.Id), ProyectoId = vm.ProyectoId, EquipoId = vm.EquipoId, OperadorId = vm.OperadorId, Desde = vm.Desde, Hasta = vm.Hasta };
                    Db.Asignaciones.Add(a);
                    Auditar("Asignación", "Asignación de equipo", $"#{a.Id}", $"{equipo!.Codigo} → {proyecto!.Codigo}");
                    Exito($"Asignación guardada: {equipo.Codigo} con {Db.Empleado(vm.OperadorId)!.Nombre} en {proyecto.Codigo}.");
                    return RedirectToAction(nameof(Index));
                }
            }
        }
        CargarListas();
        return View(vm);
    }

    [Authorize(Policy = "Propietario")]
    public IActionResult Reasignar(int id)
    {
        var a = Db.Asignaciones.FirstOrDefault(x => x.Id == id && x.Vigente);
        if (a is null) return NotFound();
        CargarListas();
        ViewBag.Desde = a.Desde > DateTime.Now ? a.Desde : DateTime.Now.Date.AddHours(DateTime.Now.Hour + 1);
        return View(a);
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Reasignar(int id, int nuevoOperadorId, DateTime desde)
    {
        var a = Db.Asignaciones.FirstOrDefault(x => x.Id == id && x.Vigente);
        if (a is null) return NotFound();
        string? error = null;
        if (nuevoOperadorId == a.OperadorId) error = "Seleccione un operador distinto al actual.";
        else if (desde <= a.Desde || desde >= a.Hasta) error = "La fecha y hora del reemplazo debe estar dentro del intervalo de la asignación.";
        else
        {
            // HU-011 esc. 3: conflicto con otro trabajo del operador
            var choque = Db.Asignaciones.FirstOrDefault(x => x.Vigente && x.Id != a.Id && x.OperadorId == nuevoOperadorId && Calculos.SeSolapan(x.Desde, x.Hasta, desde, a.Hasta));
            if (choque is not null)
                error = $"Conflicto: el operador ya está asignado a {Db.Proyecto(choque.ProyectoId)!.Codigo} del {choque.Desde:dd/MM HH:mm} al {choque.Hasta:dd/MM HH:mm}. Resuélvalo antes de guardar.";
        }
        if (error is not null)
        {
            ModelState.AddModelError("", error);
            CargarListas(); ViewBag.Desde = desde;
            return View(a);
        }
        // HU-011 esc. 1: se conserva la asignación anterior (recortada) y se crea la nueva
        var nueva = new Asignacion { Id = Db.SiguienteId(Db.Asignaciones, x => x.Id), ProyectoId = a.ProyectoId, EquipoId = a.EquipoId, OperadorId = nuevoOperadorId, Desde = desde, Hasta = a.Hasta, ReemplazaA = a.Id };
        a.Hasta = desde;
        Db.Asignaciones.Add(nueva);
        Auditar("Asignación", "Reasignación de operador", $"#{a.Id} → #{nueva.Id}", $"{Db.Empleado(a.OperadorId)!.Nombre} → {Db.Empleado(nuevoOperadorId)!.Nombre}");
        Exito("Operador reasignado. La asignación anterior se conserva y los reportes previos mantienen al operador original.");
        return RedirectToAction(nameof(Index));
    }

    private void CargarListas()
    {
        ViewBag.Proyectos = Db.Proyectos.Where(p => p.Estado == EstadoProyecto.Activo).ToList();
        ViewBag.Equipos = Db.Equipos.ToList();
        ViewBag.Operadores = Db.Empleados.Where(e => e.Activo).ToList();
        ViewBag.TodosProyectos = Db.Proyectos.ToDictionary(p => p.Id, p => p.Codigo);
        ViewBag.TodosEquipos = Db.Equipos.ToDictionary(e => e.Id, e => e.Codigo);
        ViewBag.TodosEmpleados = Db.Empleados.ToDictionary(e => e.Id, e => e.Nombre);
    }
}
