using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-030 Autorizar cartera · HU-031 Deudas y vencimientos · HU-032 Abonos · HU-033 Consultar y corregir.</summary>
[Authorize(Policy = "Registro")]
public class CreditosController : BaseController
{
    private static readonly object Candado = new();
    public CreditosController(IAlmacen db) : base(db) { }

    public IActionResult Index(string filtro = "todos")
    {
        var hoy = Hoy;
        var q = Db.Creditos.AsEnumerable();
        q = filtro switch
        {
            "vencidos" => q.Where(c => c.EstadoAl(hoy) == EstadoCredito.Vencido), // HU-033 esc. 1
            "vigentes" => q.Where(c => c.EstadoAl(hoy) == EstadoCredito.Vigente),
            "cancelados" => q.Where(c => c.EstadoAl(hoy) == EstadoCredito.Cancelado),
            _ => q
        };
        ViewBag.Filtro = filtro;
        ViewBag.Clientes = Db.Terceros.Where(t => t.Tipo == TipoTercero.Cliente).ToList();
        ViewBag.Proyectos = Db.Proyectos.ToDictionary(p => p.Id, p => p.Codigo);
        return View(q.OrderBy(c => c.Vence).ToList());
    }

    [Authorize(Policy = "Propietario")]
    public IActionResult Autorizar()
    {
        var clientes = Db.Terceros.Where(t => t.Tipo == TipoTercero.Cliente && t.Activo).ToList();
        ViewBag.Clientes = clientes;
        ViewBag.Proyectos = Db.Proyectos.ToList();
        return View();
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult CambiarCartera(int clienteId)
    {
        var c = Db.Cliente(clienteId);
        if (c is null) return NotFound();
        c.CreditoAutorizado = !c.CreditoAutorizado;
        // HU-030 esc. 3: las deudas anteriores se conservan
        Auditar("Cartera", c.CreditoAutorizado ? "Cliente incluido en la cartera de crédito" : "Nuevos créditos deshabilitados", c.Identificacion);
        Exito(c.CreditoAutorizado ? $"{c.Nombre} puede recibir créditos." : $"{c.Nombre} ya no puede recibir nuevos créditos; sus deudas y abonos se conservan.");
        return RedirectToAction(nameof(Autorizar));
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Autorizar(int clienteId, int? proyectoId, string origen, decimal monto, DateOnly vence)
    {
        var c = Db.Cliente(clienteId);
        string? err = null;
        // HU-030 esc. 2: sin autorización no hay conversión a crédito
        if (c is null || !c.CreditoAutorizado) err = "El cliente no está autorizado para la cartera de crédito. Autorícelo primero.";
        else if (monto <= 0) err = "El monto debe ser mayor que cero.";
        else if (vence <= Hoy) err = "La fecha de vencimiento debe ser futura.";
        else if (string.IsNullOrWhiteSpace(origen)) err = "Indique el origen de la deuda.";
        else if (proyectoId is > 0 && Db.Creditos.Any(x => x.ProyectoId == proyectoId && x.Saldo > 0 && x.Origen == origen.Trim()))
            err = "Ya existe un crédito con ese origen para el proyecto: no se crea una segunda deuda.";
        if (err is not null) { Error(err); return RedirectToAction(nameof(Autorizar)); }

        var cr = new Credito { Id = Db.SiguienteId(Db.Creditos, x => x.Id), ClienteId = clienteId, ProyectoId = proyectoId is > 0 ? proyectoId : null, Origen = origen.Trim(), Monto = monto, Autorizado = Hoy, Vence = vence };
        Db.Creditos.Add(cr);
        Auditar("Crédito", "Autorización de crédito", $"#{cr.Id}", $"{c!.Nombre}: {monto:N2} vence {vence:dd/MM/yyyy}");
        Exito($"Crédito #{cr.Id} autorizado para {c.Nombre} y registrada la decisión.");
        return RedirectToAction(nameof(Detalle), new { id = cr.Id });
    }

    public IActionResult Detalle(int id)
    {
        var c = Db.Creditos.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        ViewBag.Cliente = Db.Cliente(c.ClienteId);
        ViewBag.Proyecto = c.ProyectoId is int p ? Db.Proyecto(p) : null;
        ViewBag.Factura = Db.Comprobantes.FirstOrDefault(f => c.Origen.Contains(f.Consecutivo));
        return View(c);
    }

    [HttpPost]
    public IActionResult Abonar(int id, decimal monto, string medio, DateOnly fecha)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        Abono? ab = null; string? err = null; Credito? c;
        // HU-032 esc. 3: la validación del saldo y el registro ocurren juntos; dos abonos simultáneos no dejan saldo negativo
        lock (Candado)
        {
            c = Db.Creditos.FirstOrDefault(x => x.Id == id);
            if (c is null) return NotFound();
            if (monto <= 0) err = "El abono debe ser mayor que cero.";
            else if (monto > c.Saldo) err = $"El abono de {Infraestructura.Formato.Colones(monto)} excede el saldo de {Infraestructura.Formato.Colones(c.Saldo)}. El saldo se conserva.";
            else
            {
                var n = Db.Creditos.SelectMany(x => x.Abonos).Select(a => a.Id).DefaultIfEmpty(0).Max() + 1;
                ab = new Abono { Id = n, Fecha = fecha, Monto = monto, Medio = medio, Constancia = $"ABN-{n:0000}", RegistradoPor = Usuario };
                c.Abonos.Add(ab);
            }
        }
        if (err is not null) { Error(err); return RedirectToAction(nameof(Detalle), new { id }); }
        Auditar("Abono", "Registro de abono", ab!.Constancia, $"{monto:N2} al crédito #{id}");
        Exito(c!.Saldo == 0
            ? $"Abono registrado (constancia {ab.Constancia}). La deuda quedó cancelada y se conserva en el historial."
            : $"Abono registrado. Nuevo saldo: {Infraestructura.Formato.Colones(c.Saldo)}. Constancia {ab.Constancia}.");
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Revertir(int id, int abonoId, string motivo)
    {
        var c = Db.Creditos.FirstOrDefault(x => x.Id == id);
        var a = c?.Abonos.FirstOrDefault(x => x.Id == abonoId);
        if (c is null || a is null) return NotFound();
        if (string.IsNullOrWhiteSpace(motivo)) { Error("Indique el motivo de la reversión."); return RedirectToAction(nameof(Detalle), new { id }); }
        if (a.Revertido) { Aviso("Ese abono ya estaba revertido."); return RedirectToAction(nameof(Detalle), new { id }); }
        // HU-033 esc. 2: el abono se conserva y se registra la reversión
        a.Revertido = true; a.MotivoReversion = motivo.Trim();
        Auditar("Abono", "Reversión autorizada", a.Constancia, motivo);
        Exito($"Reversión registrada. El abono {a.Constancia} se conserva en el historial y el saldo se recalculó a {Infraestructura.Formato.Colones(c.Saldo)}.");
        return RedirectToAction(nameof(Detalle), new { id });
    }

    public IActionResult Constancia(int id, int abonoId)
    {
        var c = Db.Creditos.FirstOrDefault(x => x.Id == id);
        var a = c?.Abonos.FirstOrDefault(x => x.Id == abonoId);
        if (c is null || a is null) return NotFound();
        ViewBag.Credito = c; ViewBag.Cliente = Db.Cliente(c.ClienteId);
        return View(a);
    }
}

/// <summary>HU-034 Facturas de proveedores · HU-035 Cortes y próximos pagos · HU-036 Pago de obligaciones.</summary>
[Authorize(Policy = "Registro")]
public class CombustibleController : BaseController
{
    public CombustibleController(IAlmacen db) : base(db) { }

    public IActionResult Index(int? proveedorId, string estado = "pendientes")
    {
        var q = Db.Obligaciones.AsEnumerable();
        if (proveedorId is > 0) q = q.Where(o => o.ProveedorId == proveedorId);
        q = estado switch { "pagadas" => q.Where(o => o.Pagada), "todas" => q, _ => q.Where(o => !o.Pagada) };
        ViewBag.ProveedorId = proveedorId; ViewBag.EstadoFiltro = estado;
        ViewBag.Proveedores = Db.Terceros.Where(t => t.Tipo == TipoTercero.Proveedor).ToList();
        return View(q.OrderBy(o => o.Vence).ToList());
    }

    public IActionResult Crear()
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        Listas();
        return View(new ObligacionVm());
    }

    [HttpPost]
    public IActionResult Crear(ObligacionVm vm)
    {
        if (ExigirPermisoRegistro() is { } r) return r;
        // HU-034 esc. 2: misma factura del mismo proveedor
        if (Db.Obligaciones.Any(o => o.ProveedorId == vm.ProveedorId && o.NumeroFactura.Equals(vm.NumeroFactura.Trim(), StringComparison.OrdinalIgnoreCase)))
            ModelState.AddModelError(nameof(vm.NumeroFactura), "Esa factura ya está registrada para el proveedor.");
        if (vm.Vence < vm.Fecha) ModelState.AddModelError(nameof(vm.Vence), "El vencimiento no puede ser anterior a la fecha de la factura.");
        if (!ModelState.IsValid) { Listas(); return View(vm); }
        var o = new Obligacion { Id = Db.SiguienteId(Db.Obligaciones, x => x.Id), ProveedorId = vm.ProveedorId, NumeroFactura = vm.NumeroFactura.Trim(), Tipo = vm.Tipo, Vehiculo = vm.Vehiculo, Fecha = vm.Fecha, Vence = vm.Vence, Monto = vm.Monto };
        Db.Obligaciones.Add(o);
        Auditar("Obligación", "Registro de factura de proveedor", o.NumeroFactura, $"{o.Tipo} {o.Monto:N2}");
        Exito($"Obligación pendiente creada ({o.Tipo.ToString().ToLower()}). Se le dará seguimiento de vencimiento y recordatorios.");
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Corte(int? proveedorId, DateOnly? desde, DateOnly? hasta)
    {
        ViewBag.Proveedores = Db.Terceros.Where(t => t.Tipo == TipoTercero.Proveedor).ToList();
        var d = desde ?? new DateOnly(Hoy.Year, Hoy.Month, 1).AddMonths(-1);
        var h = hasta ?? Hoy;
        ViewBag.ProveedorId = proveedorId; ViewBag.Desde = d; ViewBag.Hasta = h;
        if (proveedorId is not > 0) return View(new List<Obligacion>());
        // HU-035 esc. 3: solo el proveedor y período elegidos
        return View(Db.Obligaciones.Where(o => o.ProveedorId == proveedorId && o.Fecha >= d && o.Fecha <= h).OrderBy(o => o.Fecha).ToList());
    }

    [HttpPost]
    public IActionResult Observacion(int id, string observacion, int proveedorId, DateOnly desde, DateOnly hasta)
    {
        var o = Db.Obligaciones.FirstOrDefault(x => x.Id == id);
        if (o is null) return NotFound();
        o.Observacion = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        Auditar("Obligación", "Observación de diferencia", o.NumeroFactura, observacion);
        Exito("Observación guardada para revisión.");
        return RedirectToAction(nameof(Corte), new { proveedorId, desde, hasta });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Pagar(int[] ids, string respaldo, DateOnly fecha)
    {
        if (ids.Length == 0) { Error("Seleccione las facturas que cubre el pago."); return RedirectToAction(nameof(Index)); }
        if (string.IsNullOrWhiteSpace(respaldo)) { Error("Indique el respaldo del pago (transferencia, recibo…)."); return RedirectToAction(nameof(Index)); }
        var obls = Db.Obligaciones.Where(o => ids.Contains(o.Id)).ToList();
        // HU-036 esc. 2
        var yaPagadas = obls.Where(o => o.Pagada).ToList();
        if (yaPagadas.Count > 0) { Error("Pago duplicado rechazado: ya están canceladas " + string.Join(", ", yaPagadas.Select(o => o.NumeroFactura)) + "."); return RedirectToAction(nameof(Index)); }
        int avisos = 0;
        foreach (var o in obls)
        {
            o.Pagada = true; o.PagadaEl = fecha; o.Respaldo = respaldo.Trim();
            // HU-036 esc. 3: se cancelan los avisos futuros
            foreach (var a in Db.Avisos.Where(a => a.ObligacionId == o.Id && a.Estado is EstadoAviso.Programado or EstadoAviso.Fallido))
            { a.Estado = EstadoAviso.Cancelado; a.Detalle = "Obligación pagada"; avisos++; }
        }
        Auditar("Obligación", "Pago a proveedor", string.Join(", ", obls.Select(o => o.NumeroFactura)), respaldo);
        Exito($"{obls.Count} factura(s) marcadas como pagadas por {Infraestructura.Formato.Colones(obls.Sum(o => o.Monto))}. Se cancelaron {avisos} recordatorio(s) pendiente(s).");
        return RedirectToAction(nameof(Index));
    }

    private void Listas()
    {
        ViewBag.Proveedores = Db.Terceros.Where(t => t.Tipo == TipoTercero.Proveedor && t.Activo).ToList();
        ViewBag.Equipos = Db.Equipos.Select(e => e.Codigo).ToList();
    }
}

/// <summary>HU-037 Programar avisos · HU-038 Enviar a WhatsApp · HU-039 Revisar y reintentar.</summary>
[Authorize(Policy = "Registro")]
public class RecordatoriosController : BaseController
{
    private static readonly string[] Franjas = { "06:30", "12:00" };
    public RecordatoriosController(IAlmacen db) : base(db) { }

    public IActionResult Index(string estado = "todos")
    {
        var q = Db.Avisos.AsEnumerable();
        if (Enum.TryParse<EstadoAviso>(estado, out var e)) q = q.Where(a => a.Estado == e);
        ViewBag.EstadoFiltro = estado;
        ViewBag.Obligaciones = Db.Obligaciones.ToDictionary(o => o.Id);
        ViewBag.Proveedores = Db.Terceros.ToDictionary(t => t.Id, t => t.Nombre);
        ViewBag.Destino = Db.Contacto.NumeroAvisosPropietario;
        return View(q.OrderByDescending(a => a.Fecha).ThenByDescending(a => a.Franja).ToList());
    }

    /// <summary>Simula la ejecución programada de la franja indicada (en producción la ejecuta un servicio en segundo plano).</summary>
    [HttpPost]
    public IActionResult Ejecutar(string franja, bool simularFalla)
    {
        if (!Franjas.Contains(franja)) franja = Franjas[0];
        var hoy = Hoy; int enviados = 0, fallidos = 0, omitidos = 0;
        foreach (var o in Db.Obligaciones)
        {
            var dias = o.Vence.DayNumber - hoy.DayNumber;
            if (o.Pagada || dias > 5) continue;      // HU-037 esc. 1 y 3: desde 5 días antes y solo pendientes
            // Clave única por obligación, fecha y franja
            var existente = Db.Avisos.FirstOrDefault(a => a.ObligacionId == o.Id && a.Fecha == hoy && a.Franja == franja);
            if (existente is { Estado: EstadoAviso.Enviado or EstadoAviso.Entregado or EstadoAviso.Cancelado }) { omitidos++; continue; } // HU-039 esc. 2
            var aviso = existente ?? new Aviso { Id = Db.SiguienteId(Db.Avisos, a => a.Id), ObligacionId = o.Id, Fecha = hoy, Franja = franja };
            if (existente is null) Db.Avisos.Add(aviso);
            aviso.Intentos++;
            if (simularFalla)
            {
                // HU-038 esc. 2: el aviso interno permanece y se registra el fallo
                aviso.Estado = EstadoAviso.Fallido; aviso.Detalle = "WhatsApp Cloud API no disponible (simulado). El aviso interno sigue visible en el panel."; fallidos++;
            }
            else
            {
                aviso.Estado = EstadoAviso.Enviado; aviso.IdExterno = $"wamid.{Guid.NewGuid():N}"[..20];
                aviso.Detalle = dias < 0 ? $"Obligación vencida hace {-dias} día(s)" : $"Vence en {dias} día(s)"; enviados++;
            }
        }
        Auditar("Recordatorio", $"Ejecución de franja {franja}", hoy.ToString("dd/MM/yyyy"), $"Enviados {enviados}, fallidos {fallidos}, omitidos {omitidos}");
        if (fallidos > 0) Aviso($"Franja {franja}: {fallidos} aviso(s) fallaron y quedaron registrados para reintento. Los avisos internos siguen disponibles.");
        else Exito($"Franja {franja}: {enviados} aviso(s) enviados a WhatsApp; {omitidos} ya se habían enviado y no se repitieron.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Reintentar(int id)
    {
        var a = Db.Avisos.FirstOrDefault(x => x.Id == id);
        if (a is null) return NotFound();
        var o = Db.Obligaciones.First(x => x.Id == a.ObligacionId);
        if (a.Estado is EstadoAviso.Enviado or EstadoAviso.Entregado) { Aviso("La franja ya fue confirmada; no se vuelve a enviar."); return RedirectToAction(nameof(Index)); }
        a.Intentos++;
        if (o.Pagada)
        {
            // HU-039 esc. 3
            a.Estado = EstadoAviso.Cancelado; a.Detalle = "Cancelado: la obligación se pagó después del fallo.";
            Aviso("La obligación ya está pagada: el reintento se canceló sin enviar.");
        }
        else
        {
            // HU-039 esc. 1: actualiza el resultado de la misma franja
            a.Estado = EstadoAviso.Enviado; a.IdExterno = $"wamid.{Guid.NewGuid():N}"[..20]; a.Detalle = "Reintento aceptado por el servicio";
            Exito($"Reintento enviado para la franja {a.Franja} del {a.Fecha:dd/MM/yyyy}.");
        }
        Auditar("Recordatorio", "Reintento de aviso", $"#{a.Id}", a.Detalle ?? "");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Simula el webhook de Meta que informa la entrega técnica (no confirma lectura, HU-038 esc. 3).</summary>
    [HttpPost]
    public IActionResult SimularEntrega(int id)
    {
        var a = Db.Avisos.FirstOrDefault(x => x.Id == id);
        if (a is null || a.Estado != EstadoAviso.Enviado) return RedirectToAction(nameof(Index));
        a.Estado = EstadoAviso.Entregado; a.Detalle = "Entregado al dispositivo (estado técnico de Meta; no confirma lectura)";
        Exito("Estado de entrega actualizado desde el webhook.");
        return RedirectToAction(nameof(Index));
    }
}
