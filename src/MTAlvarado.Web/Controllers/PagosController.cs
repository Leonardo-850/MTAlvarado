using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;

namespace MTAlvarado.Web.Controllers;

/// <summary>
/// HU-017 Reglas de pago · HU-018 Preparar pago semanal · HU-019 Deducciones y anticipos ·
/// HU-020 Aprobar y registrar pagos · HU-021 Comprobantes e historial.
/// </summary>
[Authorize(Policy = "Registro")]
public class PagosController : BaseController
{
    public PagosController(IAlmacen db) : base(db) { }

    public IActionResult Index()
    {
        ViewBag.Empleados = Db.Empleados.ToDictionary(e => e.Id, e => e.Nombre);
        return View(Db.Pagos.OrderByDescending(p => p.SemanaInicio).ThenBy(p => p.EmpleadoId).ToList());
    }

    // ---------- HU-017 ----------
    [Authorize(Policy = "Propietario")]
    public IActionResult Reglas() => View(Db.ReglasPago.OrderByDescending(r => r.VigenteDesde).ToList());

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Reglas(ReglaPago regla)
    {
        var errores = new List<string>();
        if (regla.DivisorHoras <= 0) errores.Add("Defina el divisor de horas para convertir el salario semanal en tarifa por hora.");
        if (regla.LimiteDiario <= 0 || regla.LimiteSemanal <= 0) errores.Add("Los límites diario y semanal deben ser mayores que cero.");
        if (regla.FactorHoraExtra < 1) errores.Add("El factor de horas extra no puede ser menor que 1.");
        if (regla.PorcentajeCcssObrero < 0 || regla.PorcentajeCcssObrero > 100) errores.Add("El porcentaje de deducción obrera no es válido.");
        if (regla.FactorFeriado is < 1) errores.Add("El factor de feriado no puede ser menor que 1.");
        if (string.IsNullOrWhiteSpace(regla.Fuente)) errores.Add("Indique la fuente normativa de la regla.");
        if (errores.Count > 0) { Error(string.Join(" ", errores)); return RedirectToAction(nameof(Reglas)); }

        regla.Id = Db.SiguienteId(Db.ReglasPago, r => r.Id);
        Db.ReglasPago.Add(regla);
        Auditar("Regla de pago", "Nueva regla con vigencia", $"#{regla.Id}", $"Desde {regla.VigenteDesde:dd/MM/yyyy}");
        // HU-017 esc. 3: las reglas anteriores y los pagos cerrados no se recalculan
        Exito($"Regla guardada con vigencia desde {regla.VigenteDesde:dd/MM/yyyy}. Los pagos cerrados conservan los valores aplicados.");
        return RedirectToAction(nameof(Reglas));
    }

    // ---------- HU-018 / HU-019 ----------
    public IActionResult Preparar(int? empleadoId, DateOnly? semana, bool feriado = false, decimal adicional = 0, decimal otras = 0)
    {
        var lunes = LunesDe(semana ?? Hoy);
        ViewBag.Empleados = Db.Empleados.Where(e => e.Activo).ToList();
        ViewBag.Semana = lunes; ViewBag.EmpleadoId = empleadoId; ViewBag.Feriado = feriado; ViewBag.Adicional = adicional; ViewBag.Otras = otras;
        if (empleadoId is null) return View(null);

        var calc = Calcular(empleadoId.Value, lunes, feriado, adicional, otras, out var avisos, out var bloqueos, out var dias);
        ViewBag.Avisos = avisos; ViewBag.Bloqueos = bloqueos; ViewBag.Dias = dias;
        ViewBag.Existente = Db.Pagos.FirstOrDefault(p => p.EmpleadoId == empleadoId && p.SemanaInicio == lunes);
        return View(calc);
    }

    [HttpPost]
    public IActionResult Guardar(int empleadoId, DateOnly semana, bool feriado, decimal adicional, decimal otras)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        var lunes = LunesDe(semana);
        // HU-020 esc. 3: un pago por empleado y período
        var existente = Db.Pagos.FirstOrDefault(p => p.EmpleadoId == empleadoId && p.SemanaInicio == lunes);
        if (existente is not null)
        {
            Error($"El empleado ya tiene el pago #{existente.Id} para esa semana. Consulte el registro existente.");
            return RedirectToAction(nameof(Detalle), new { id = existente.Id });
        }
        var calc = Calcular(empleadoId, lunes, feriado, adicional, otras, out _, out var bloqueos, out _);
        if (calc is null || bloqueos.Count > 0)
        {
            Error(string.Join(" ", bloqueos));
            return RedirectToAction(nameof(Preparar), new { empleadoId, semana = lunes, feriado, adicional, otras });
        }
        calc.Id = Db.SiguienteId(Db.Pagos, p => p.Id);
        Db.Pagos.Add(calc);
        Auditar("Pago", "Preparación de pago semanal", $"#{calc.Id}", $"{Db.Empleado(empleadoId)!.Nombre}, semana {lunes:dd/MM/yyyy}");
        Exito("Cálculo guardado en preparación. Queda pendiente de la aprobación del propietario.");
        return RedirectToAction(nameof(Detalle), new { id = calc.Id });
    }

    public IActionResult Detalle(int id)
    {
        var p = Db.Pagos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        ViewBag.Empleado = Db.Empleado(p.EmpleadoId);
        ViewBag.Anticipo = Db.Anticipos.FirstOrDefault(a => a.EmpleadoId == p.EmpleadoId);
        return View(p);
    }

    // ---------- HU-020 ----------
    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Aprobar(int id)
    {
        var p = Db.Pagos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        if (p.Estado != EstadoPago.EnPreparacion) { Aviso("El pago ya fue aprobado."); return RedirectToAction(nameof(Detalle), new { id }); }
        var anticipo = Db.Anticipos.FirstOrDefault(a => a.EmpleadoId == p.EmpleadoId);
        // HU-019 esc. 3
        if (p.Neto < 0 || (p.CuotaAnticipo > 0 && (anticipo is null || p.CuotaAnticipo > anticipo.Saldo)))
        {
            Error("La aprobación se bloqueó: una deducción excede el saldo autorizado o el neto resulta negativo. Revise el cálculo.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        p.Estado = EstadoPago.Aprobado; p.AprobadoPor = Usuario;
        if (anticipo is not null && p.CuotaAnticipo > 0) anticipo.Saldo -= p.CuotaAnticipo; // HU-019 esc. 2: una sola vez
        Auditar("Pago", "Aprobación de pago", $"#{p.Id}", Infraestructura.Formato.Colones(p.Neto));
        Exito("Pago aprobado. Aún no se marca como pagado: registre la entrega cuando se realice.");
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult RegistrarPago(int id, DateTime fecha, string medio, string referencia)
    {
        var p = Db.Pagos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        if (p.Estado != EstadoPago.Aprobado) { Error("Solo se registra el pago de un cálculo aprobado."); return RedirectToAction(nameof(Detalle), new { id }); }
        if (string.IsNullOrWhiteSpace(medio)) { Error("Indique el medio de pago."); return RedirectToAction(nameof(Detalle), new { id }); }
        p.Estado = EstadoPago.Pagado; p.PagadoEl = fecha; p.MedioPago = medio; p.Referencia = referencia;
        Auditar("Pago", "Registro de pago realizado", $"#{p.Id}", $"{medio} {referencia}");
        Exito("Pago registrado como realizado; se conserva la referencia como evidencia.");
        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- HU-021 ----------
    public IActionResult Comprobante(int id)
    {
        var p = Db.Pagos.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        if (p.Estado == EstadoPago.EnPreparacion)
        {
            Error("El cálculo sigue en preparación: no puede emitirse el comprobante definitivo hasta que el propietario lo apruebe.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        ViewBag.Empleado = Db.Empleado(p.EmpleadoId);
        return View(p);
    }

    public IActionResult Historial(int? empleadoId, DateOnly? desde, DateOnly? hasta)
    {
        ViewBag.Empleados = Db.Empleados.ToList();
        ViewBag.EmpleadoId = empleadoId;
        ViewBag.Desde = desde ?? Hoy.AddMonths(-3);
        ViewBag.Hasta = hasta ?? Hoy;
        var q = Db.Pagos.Where(p => p.SemanaInicio >= (DateOnly)ViewBag.Desde && p.SemanaInicio <= (DateOnly)ViewBag.Hasta);
        if (empleadoId is > 0) q = q.Where(p => p.EmpleadoId == empleadoId);
        return View(q.OrderByDescending(p => p.SemanaInicio).ToList());
    }

    /// <summary>Calcula el pago de la semana sin guardarlo. Devuelve avisos (no bloquean) y bloqueos.</summary>
    private PagoEmpleado? Calcular(int empleadoId, DateOnly lunes, bool feriado, decimal adicional, decimal otras,
        out List<string> avisos, out List<string> bloqueos, out List<(DateOnly Dia, decimal Horas)> dias)
    {
        avisos = new(); bloqueos = new(); dias = new();
        var emp = Db.Empleado(empleadoId);
        if (emp is null) { bloqueos.Add("Empleado no encontrado."); return null; }
        var regla = Db.ReglasPago.Where(r => r.VigenteDesde <= lunes && r.ValidadaPorPropietario).OrderByDescending(r => r.VigenteDesde).FirstOrDefault();
        // HU-017 esc. 2
        if (regla is null || regla.DivisorHoras <= 0)
        {
            bloqueos.Add("No hay una regla de pago validada con divisor de horas para esa semana. Configure las reglas de pago.");
            return null;
        }
        var salario = emp.HistorialSalarial.Where(h => h.Desde <= lunes).OrderByDescending(h => h.Desde).Select(h => h.SalarioSemanal).FirstOrDefault();
        if (salario == 0) salario = emp.SalarioBaseSemanal;

        var domingo = lunes.AddDays(6);
        var reportes = Db.Reportes.Where(r => r.OperadorId == empleadoId && r.Fecha >= lunes && r.Fecha <= domingo).ToList();
        var aprobados = reportes.Where(r => r.Estado == EstadoReporte.Aprobado).ToList();
        var pendientes = reportes.Count - aprobados.Count;
        // HU-015 esc. 3
        if (pendientes > 0) avisos.Add($"Hay {pendientes} reporte(s) de la semana sin aprobar; no se incluyen en el cálculo.");

        dias = aprobados.GroupBy(r => r.Fecha).Select(g => (g.Key, g.Sum(r => r.HorasLaborales))).OrderBy(d => d.Key).ToList();
        var tarifa = Calculos.TarifaOrdinaria(salario, regla.DivisorHoras);
        var extra = Calculos.HorasExtra(dias.Select(d => d.Horas), regla.LimiteDiario, regla.LimiteSemanal);
        // HU-018 esc. 3
        if (feriado && regla.FactorFeriado is null)
            bloqueos.Add("Se reportó un feriado, pero la regla vigente no tiene configurado el factor de feriado. Complete la regla antes de aprobar.");
        if (adicional < 0 || otras < 0) bloqueos.Add("Los montos adicionales y deducciones no pueden ser negativos.");

        var pago = new PagoEmpleado
        {
            EmpleadoId = empleadoId, SemanaInicio = lunes, SalarioBase = salario, TarifaOrdinaria = tarifa, HorasExtra = extra,
            MontoExtra = Math.Round(extra * tarifa * regla.FactorHoraExtra, 2), Adicional = adicional, OtrasDeducciones = otras,
            HorasAprobadas = dias.Sum(d => d.Horas), ReglaId = regla.Id
        };
        // HU-019 esc. 1: deducción obrera sobre el bruto; los aportes patronales no se cargan al empleado
        pago.DeduccionCcss = Math.Round(pago.Bruto * regla.PorcentajeCcssObrero / 100m, 2);
        var anticipo = Db.Anticipos.FirstOrDefault(a => a.EmpleadoId == empleadoId && a.Saldo > 0);
        if (anticipo is not null) pago.CuotaAnticipo = Math.Min(anticipo.CuotaSemanal, anticipo.Saldo);
        if (pago.Neto < 0) bloqueos.Add("El neto resulta negativo. Revise las deducciones.");
        return pago;
    }
}
