using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>
/// HU-013 Transcribir reportes · HU-014 Calcular horas · HU-015 Revisar y aprobar · HU-016 Corregir con historial.
/// </summary>
[Authorize(Policy = "Registro")]
public class ReportesController : BaseController
{
    public ReportesController(IAlmacen db) : base(db) { }

    public IActionResult Index(EstadoReporte? estado, int? proyectoId)
    {
        var q = Db.Reportes.AsEnumerable();
        if (estado is not null) q = q.Where(r => r.Estado == estado);
        if (proyectoId is > 0) q = q.Where(r => r.ProyectoId == proyectoId);
        ViewBag.Estado = estado; ViewBag.ProyectoId = proyectoId;
        Nombres();
        return View(q.OrderByDescending(r => r.Fecha).ThenByDescending(r => r.Folio).ToList());
    }

    public IActionResult Crear(int? proyectoId)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        Listas();
        return View("Formulario", new ReporteVm { ProyectoId = proyectoId ?? 0 });
    }

    [HttpPost]
    public IActionResult Crear(ReporteVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        Validar(vm, null);
        if (!ModelState.IsValid) { Listas(); return View("Formulario", vm); }

        var rep = new ReporteCampo { Id = Db.SiguienteId(Db.Reportes, x => x.Id), RegistradoPor = Usuario };
        Copiar(vm, rep);
        Db.Reportes.Add(rep);
        Auditar("Reporte", "Transcripción de reporte", $"{rep.Talonario}-{rep.Folio}", $"{rep.HorasLaborales} h");
        Exito($"Reporte {rep.Talonario}-{rep.Folio} guardado como pendiente de revisión ({Infraestructura.Formato.Horas(rep.HorasLaborales)}).");
        return RedirectToAction(nameof(Detalle), new { id = rep.Id });
    }

    public IActionResult Detalle(int id)
    {
        var r = Db.Reportes.FirstOrDefault(x => x.Id == id);
        if (r is null) return NotFound();
        Nombres();
        ViewBag.Cargo = Db.Cargos.FirstOrDefault(c => c.ReporteId == id);
        return View(r);
    }

    public IActionResult Editar(int id)
    {
        var r = Db.Reportes.FirstOrDefault(x => x.Id == id);
        if (r is null) return NotFound();
        if (ExigirPermisoRegistro() is { } res) return res;
        Listas();
        ViewBag.Estado = r.Estado;
        return View("Formulario", new ReporteVm
        {
            Id = r.Id, Talonario = r.Talonario, Folio = r.Folio, Fecha = r.Fecha, ProyectoId = r.ProyectoId, EquipoId = r.EquipoId,
            OperadorId = r.OperadorId, Sitio = r.Sitio, Entrada = r.Entrada, Salida = r.Salida, HorometroInicial = r.HorometroInicial,
            HorometroFinal = r.HorometroFinal, KmInicial = r.KmInicial, KmFinal = r.KmFinal, Actividades = r.Actividades, ConfirmarRelacion = true
        });
    }

    [HttpPost]
    public IActionResult Editar(ReporteVm vm)
    {
        if (ExigirPermisoRegistro() is { } res) return res;
        var r = Db.Reportes.FirstOrDefault(x => x.Id == vm.Id);
        if (r is null) return NotFound();
        if (string.IsNullOrWhiteSpace(vm.Motivo)) ModelState.AddModelError(nameof(vm.Motivo), "Indique el motivo de la corrección.");
        Validar(vm, r.Id);
        if (!ModelState.IsValid) { Listas(); ViewBag.Estado = r.Estado; return View("Formulario", vm); }

        // HU-016: se conserva la versión anterior y el reporte vuelve a revisión
        r.Versiones.Add(new VersionReporte(DateTime.Now, Usuario, r.Entrada, r.Salida, vm.Motivo!));
        var estabaAprobado = r.Estado == EstadoReporte.Aprobado;
        Copiar(vm, r);
        r.Estado = EstadoReporte.PendienteRevision;
        r.AprobadoPor = null; r.AprobadoEl = null;

        var mensajes = new List<string> { "Reporte corregido; se conservó la versión anterior y volvió a revisión." };
        var semana = LunesDe(r.Fecha);
        var pago = Db.Pagos.FirstOrDefault(p => p.EmpleadoId == r.OperadorId && p.SemanaInicio == semana && p.Estado != EstadoPago.EnPreparacion);
        if (estabaAprobado && pago is not null)
            mensajes.Add($"Las horas ya sustentan el pago #{pago.Id}: el comprobante se conserva y queda un ajuste pendiente de aprobación.");
        var cargo = Db.Cargos.FirstOrDefault(c => c.ReporteId == r.Id);
        if (cargo?.FacturaId is int f)
            mensajes.Add($"El reporte sustenta cargos de la factura #{f}: la factura original no se modifica y debe registrarse el documento de ajuste.");
        Auditar("Reporte", "Corrección de reporte", $"{r.Talonario}-{r.Folio}", vm.Motivo!);
        if (mensajes.Count > 1) Aviso(string.Join(" ", mensajes)); else Exito(mensajes[0]);
        return RedirectToAction(nameof(Detalle), new { id = r.Id });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Aprobar(int id)
    {
        var r = Db.Reportes.FirstOrDefault(x => x.Id == id);
        if (r is null) return NotFound();
        if (r.Estado == EstadoReporte.Aprobado) { Aviso("El reporte ya estaba aprobado."); return RedirectToAction(nameof(Detalle), new { id }); }
        r.Estado = EstadoReporte.Aprobado; r.AprobadoPor = Usuario; r.AprobadoEl = DateTime.Now; r.Observacion = null;
        Auditar("Reporte", "Aprobación de horas", $"{r.Talonario}-{r.Folio}");
        Exito($"Horas aprobadas por {Usuario} el {DateTime.Now:dd/MM/yyyy HH:mm}. Ya pueden usarse en el cálculo de pagos.");
        return RedirectToAction(nameof(Index), new { estado = EstadoReporte.PendienteRevision });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Devolver(int id, string observacion)
    {
        var r = Db.Reportes.FirstOrDefault(x => x.Id == id);
        if (r is null) return NotFound();
        if (string.IsNullOrWhiteSpace(observacion)) { Error("Escriba la observación para devolver el reporte."); return RedirectToAction(nameof(Detalle), new { id }); }
        r.Estado = EstadoReporte.Devuelto; r.Observacion = observacion.Trim();
        Auditar("Reporte", "Devolución con observación", $"{r.Talonario}-{r.Folio}", observacion);
        Exito("Reporte devuelto. Queda fuera del cálculo hasta que se corrija y se apruebe.");
        return RedirectToAction(nameof(Index), new { estado = EstadoReporte.PendienteRevision });
    }

    private void Validar(ReporteVm vm, int? idActual)
    {
        // HU-014 esc. 3
        if (vm.Salida <= vm.Entrada)
            ModelState.AddModelError(nameof(vm.Salida), "La salida debe ser posterior a la entrada en fecha y hora.");
        if (vm.KmInicial is decimal ki && vm.KmFinal is decimal kf && kf < ki)
            ModelState.AddModelError(nameof(vm.KmFinal), "El kilometraje final no puede ser menor que el inicial.");
        if (vm.HorometroInicial is decimal hi && vm.HorometroFinal is decimal hf && hf < hi)
            ModelState.AddModelError(nameof(vm.HorometroFinal), "El horómetro final no puede ser menor que el inicial.");
        // HU-013 esc. 2: folio único por talonario
        var dup = Db.Reportes.FirstOrDefault(r => r.Id != idActual && r.Talonario.Equals(vm.Talonario.Trim(), StringComparison.OrdinalIgnoreCase) && r.Folio == vm.Folio.Trim());
        if (dup is not null)
            ModelState.AddModelError(nameof(vm.Folio), $"El folio {vm.Talonario}-{vm.Folio} ya está registrado ({dup.Fecha:dd/MM/yyyy}). No se puede contabilizar dos veces.");
        // HU-013 esc. 3: el equipo debe corresponder a una asignación del período
        if (vm.ProyectoId > 0 && vm.EquipoId > 0 && !vm.ConfirmarRelacion)
        {
            var ok = Db.Asignaciones.Any(a => a.ProyectoId == vm.ProyectoId && a.EquipoId == vm.EquipoId && Calculos.SeSolapan(a.Desde, a.Hasta, vm.Entrada, vm.Salida));
            if (!ok)
            {
                ModelState.AddModelError(nameof(vm.ConfirmarRelacion), "El equipo no tiene una asignación a este proyecto en ese período. Revise la relación o confírmela para guardar.");
                ViewBag.PedirConfirmacion = true;
            }
        }
    }

    private static void Copiar(ReporteVm vm, ReporteCampo r)
    {
        r.Talonario = vm.Talonario.Trim().ToUpperInvariant(); r.Folio = vm.Folio.Trim(); r.Fecha = vm.Fecha; r.ProyectoId = vm.ProyectoId;
        r.EquipoId = vm.EquipoId; r.OperadorId = vm.OperadorId; r.Sitio = vm.Sitio; r.Entrada = vm.Entrada; r.Salida = vm.Salida;
        r.HorometroInicial = vm.HorometroInicial; r.HorometroFinal = vm.HorometroFinal; r.KmInicial = vm.KmInicial; r.KmFinal = vm.KmFinal;
        r.Actividades = vm.Actividades.Trim();
    }

    private void Listas()
    {
        ViewBag.Proyectos = Db.Proyectos.Where(p => p.Estado == EstadoProyecto.Activo).ToList();
        ViewBag.Equipos = Db.Equipos.ToList();
        ViewBag.Operadores = Db.Empleados.Where(e => e.Activo).ToList();
    }

    private void Nombres()
    {
        ViewBag.NProyectos = Db.Proyectos.ToDictionary(p => p.Id, p => p.Codigo);
        ViewBag.NEquipos = Db.Equipos.ToDictionary(e => e.Id, e => e.Codigo);
        ViewBag.NEmpleados = Db.Empleados.ToDictionary(e => e.Id, e => e.Nombre);
        ViewBag.ListaProyectos = Db.Proyectos.ToList();
    }
}
