using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>
/// HU-022 Cargos de equipo · HU-023 Material y envío · HU-024 Cortes semanales · HU-025 Consolidado y saldos.
/// </summary>
[Authorize(Policy = "Registro")]
public class CargosController : BaseController
{
    private static readonly object Candado = new();
    public CargosController(IAlmacen db) : base(db) { }

    public IActionResult Index(int? proyectoId)
    {
        var q = Db.Cargos.AsEnumerable();
        if (proyectoId is > 0) q = q.Where(c => c.ProyectoId == proyectoId);
        ViewBag.ProyectoId = proyectoId;
        ViewBag.Proyectos = Db.Proyectos.ToList();
        ViewBag.Equipos = Db.Equipos.Where(e => e.Operativo).ToList();
        ViewBag.SinCargo = Db.Reportes.Count(r => r.Estado == EstadoReporte.Aprobado && !Db.Cargos.Any(c => c.ReporteId == r.Id));
        return View(q.OrderByDescending(c => c.Fecha).ThenByDescending(c => c.Id).ToList());
    }

    /// <summary>HU-022: genera un único cargo por reporte aprobado con la tarifa vigente a la fecha del reporte.</summary>
    [HttpPost]
    public IActionResult CalcularMaquinaria()
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        int creados = 0;
        lock (Candado)
        {
            foreach (var rep in Db.Reportes.Where(x => x.Estado == EstadoReporte.Aprobado).ToList())
            {
                if (Db.Cargos.Any(c => c.ReporteId == rep.Id)) continue; // esc. 3: sin duplicar
                var eq = Db.Equipo(rep.EquipoId)!;
                var tarifa = eq.HistorialTarifas.Where(t => t.Desde <= rep.Fecha).OrderByDescending(t => t.Desde).Select(t => t.Valor).FirstOrDefault();
                if (tarifa == 0) tarifa = eq.TarifaHora;
                // Los cobros horarios usan la entrada y salida del equipo (DN01)
                var horas = Calculos.HorasEntre(rep.Entrada, rep.Salida);
                Db.Cargos.Add(new Cargo
                {
                    Id = Db.SiguienteId(Db.Cargos, c => c.Id), ProyectoId = rep.ProyectoId, Tipo = TipoCargo.Maquinaria, Fecha = rep.Fecha,
                    Descripcion = $"{eq.Codigo} · folio {rep.Talonario}-{rep.Folio}", Cantidad = horas, Unidad = "h", PrecioUnitario = tarifa, ReporteId = rep.Id
                });
                creados++;
            }
        }
        if (creados == 0) Aviso("No hay reportes aprobados sin cargo. Cada reporte conserva un único cargo.");
        else { Auditar("Cargo", "Cálculo de cargos de maquinaria", $"{creados} reporte(s)"); Exito($"Se calcularon {creados} cargo(s) de maquinaria con la tarifa vigente de cada reporte."); }
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Material(int? proyectoId)
    {
        ViewBag.Proyectos = Db.Proyectos.Where(p => p.Estado == EstadoProyecto.Activo).ToList();
        ViewBag.Materiales = Db.Materiales.ToList();
        ViewBag.TarifaKm = Db.Transporte.PorKilometro;
        return View(new MaterialEnvioVm { ProyectoId = proyectoId ?? 0 });
    }

    [HttpPost]
    public IActionResult Material(MaterialEnvioVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        var mat = Db.Materiales.FirstOrDefault(m => m.Id == vm.MaterialId);
        if (!ModelState.IsValid || mat is null)
        {
            if (mat is null && vm.MaterialId > 0) ModelState.AddModelError(nameof(vm.MaterialId), "Seleccione el material.");
            ViewBag.Proyectos = Db.Proyectos.Where(p => p.Estado == EstadoProyecto.Activo).ToList();
            ViewBag.Materiales = Db.Materiales.ToList();
            ViewBag.TarifaKm = Db.Transporte.PorKilometro;
            return View(vm);
        }
        var cMat = new Cargo { Id = Db.SiguienteId(Db.Cargos, c => c.Id), ProyectoId = vm.ProyectoId, Tipo = TipoCargo.Material, Fecha = vm.Fecha, Descripcion = mat.Material, Cantidad = vm.Cantidad, Unidad = "m³", PrecioUnitario = mat.PrecioUnidad };
        Db.Cargos.Add(cMat);
        decimal envio = 0;
        if (vm.KmFacturables > 0)
        {
            // HU-023 esc. 2: distancia facturable identificada; el kilometraje del vehículo es solo control
            var cEnv = new Cargo { Id = Db.SiguienteId(Db.Cargos, c => c.Id), ProyectoId = vm.ProyectoId, Tipo = TipoCargo.Envio, Fecha = vm.Fecha, Descripcion = $"Envío de {mat.Material.ToLower()} ({vm.KmFacturables:0.##} km facturables)", Cantidad = vm.KmFacturables, Unidad = "km", PrecioUnitario = Db.Transporte.PorKilometro };
            Db.Cargos.Add(cEnv);
            envio = cEnv.Monto;
        }
        Auditar("Cargo", "Registro de material y envío", Db.Proyecto(vm.ProyectoId)!.Codigo, $"{vm.Cantidad} m³ {mat.Material}");
        Exito($"Entrega registrada: material {Infraestructura.Formato.Colones(cMat.Monto)}, envío {Infraestructura.Formato.Colones(envio)}, total antes de impuestos {Infraestructura.Formato.Colones(cMat.Monto + envio)}.");
        return RedirectToAction(nameof(Index), new { proyectoId = vm.ProyectoId });
    }

    public IActionResult Cortes(int proyectoId, DateOnly? semana)
    {
        var p = Db.Proyecto(proyectoId);
        if (p is null) return NotFound();
        var lunes = LunesDe(semana ?? Hoy);
        ViewBag.Proyecto = p; ViewBag.Semana = lunes; ViewBag.Cliente = Db.Cliente(p.ClienteId);
        ViewBag.CargosSemana = Db.Cargos.Where(c => c.ProyectoId == proyectoId && c.Fecha >= lunes && c.Fecha <= lunes.AddDays(6)).OrderBy(c => c.Fecha).ToList();
        ViewBag.Acumulado = Db.Cargos.Where(c => c.ProyectoId == proyectoId && c.Fecha < lunes).Sum(c => c.Monto);
        ViewBag.Abonos = Db.Creditos.Where(c => c.ProyectoId == proyectoId).SelectMany(c => c.Abonos).Where(a => !a.Revertido).Sum(a => a.Monto);
        return View(Db.Cortes.Where(c => c.ProyectoId == proyectoId).OrderByDescending(c => c.Desde).ToList());
    }

    [HttpPost]
    public IActionResult GenerarCorte(int proyectoId, DateOnly semana)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        var lunes = LunesDe(semana);
        var cargos = Db.Cargos.Where(c => c.ProyectoId == proyectoId && c.Fecha >= lunes && c.Fecha <= lunes.AddDays(6)).ToList();
        if (cargos.Count == 0) { Error("No hay cargos en la semana seleccionada."); return RedirectToAction(nameof(Cortes), new { proyectoId, semana = lunes }); }
        if (Db.Cortes.Any(c => c.ProyectoId == proyectoId && c.Desde == lunes)) { Aviso("Ya existe un corte para esa semana; se muestra el existente."); return RedirectToAction(nameof(Cortes), new { proyectoId, semana = lunes }); }
        // HU-024 esc. 3: el período y los acumulados se distinguen sin volver a sumar
        var corte = new Corte
        {
            Id = Db.SiguienteId(Db.Cortes, c => c.Id), ProyectoId = proyectoId, Desde = lunes, Hasta = lunes.AddDays(6),
            MontoPeriodo = cargos.Sum(c => c.Monto), Acumulado = Db.Cargos.Where(c => c.ProyectoId == proyectoId && c.Fecha < lunes).Sum(c => c.Monto), Generado = DateTime.Now
        };
        foreach (var c in cargos) c.CorteId ??= corte.Id;
        Db.Cortes.Add(corte);
        Auditar("Corte", "Generación de corte semanal", Db.Proyecto(proyectoId)!.Codigo, $"{lunes:dd/MM/yyyy}");
        // HU-024 esc. 2: no se emite factura automática
        Exito("Estado de cuenta generado. No se emitió ninguna factura: la emisión es una decisión del propietario.");
        return RedirectToAction(nameof(EstadoCuenta), new { id = corte.Id });
    }

    public IActionResult EstadoCuenta(int id)
    {
        var corte = Db.Cortes.FirstOrDefault(c => c.Id == id);
        if (corte is null) return NotFound();
        var p = Db.Proyecto(corte.ProyectoId)!;
        ViewBag.Proyecto = p; ViewBag.Cliente = Db.Cliente(p.ClienteId);
        ViewBag.Cargos = Db.Cargos.Where(c => c.ProyectoId == p.Id && c.Fecha >= corte.Desde && c.Fecha <= corte.Hasta).OrderBy(c => c.Fecha).ToList();
        ViewBag.Abonos = Db.Creditos.Where(c => c.ProyectoId == p.Id).SelectMany(c => c.Abonos).Where(a => !a.Revertido && a.Fecha <= corte.Hasta).Sum(a => a.Monto);
        return View(corte);
    }

    /// <summary>HU-025: cargos únicos, facturas, pagos y saldo del proyecto.</summary>
    public IActionResult Consolidado(int proyectoId)
    {
        var p = Db.Proyecto(proyectoId);
        if (p is null) return NotFound();
        ViewBag.Proyecto = p; ViewBag.Cliente = Db.Cliente(p.ClienteId);
        // Cada cargo se cuenta una sola vez aunque figure en un corte y en el cierre (esc. 2)
        var cargos = Db.Cargos.Where(c => c.ProyectoId == proyectoId).DistinctBy(c => c.Id).ToList();
        ViewBag.Cargos = cargos;
        ViewBag.Facturas = Db.Comprobantes.Where(c => c.ProyectoId == proyectoId).ToList();
        ViewBag.Abonos = Db.Creditos.Where(c => c.ProyectoId == proyectoId).SelectMany(c => c.Abonos.Select(a => (Credito: c.Id, Abono: a))).ToList();
        ViewBag.Cortes = Db.Cortes.Count(c => c.ProyectoId == proyectoId);
        return View();
    }
}
