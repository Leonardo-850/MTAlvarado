using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;

namespace MTAlvarado.Web.Controllers;

/// <summary>
/// HU-026 Datos tributarios · HU-027 Emisión por decisión del propietario ·
/// HU-028 Transmisión y seguimiento · HU-029 Ajustes y entrega.
/// La comunicación con Hacienda se simula en esta entrega (capa de presentación).
/// </summary>
[Authorize(Policy = "Registro")]
public class FacturacionController : BaseController
{
    private static readonly object Candado = new();
    public FacturacionController(IAlmacen db) : base(db) { }

    public IActionResult Index(EstadoComprobante? estado)
    {
        var q = Db.Comprobantes.AsEnumerable();
        if (estado is not null) q = q.Where(c => c.Estado == estado);
        ViewBag.Estado = estado;
        ViewBag.Proyectos = Db.Proyectos.ToDictionary(p => p.Id, p => p.Codigo);
        return View(q.OrderByDescending(c => c.Emitido).ToList());
    }

    // ---------- HU-026 ----------
    [Authorize(Policy = "Propietario")]
    public IActionResult Configuracion() => View(Db.Tributaria);

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Configuracion(ConfiguracionTributaria c, string accion)
    {
        if (accion == "probar")
        {
            var faltantes = Faltantes(c);
            if (faltantes.Count > 0) Error("La factura de prueba no pasó la validación. Falta: " + string.Join(", ", faltantes) + ".");
            else Exito($"Factura de prueba válida: estructura completa, subtotal ₡100 000,00, IVA {c.TarifaIva}% = {Infraestructura.Formato.Colones(100000 * c.TarifaIva / 100)}.");
            return View(c);
        }
        // HU-026 esc. 3: los comprobantes ya emitidos conservan los datos usados
        var t = Db.Tributaria;
        t.NombreEmisor = c.NombreEmisor; t.IdentificacionEmisor = c.IdentificacionEmisor; t.TipoIdentificacion = c.TipoIdentificacion;
        t.CodigoActividad = c.CodigoActividad; t.CorreoEmisor = c.CorreoEmisor; t.Moneda = c.Moneda; t.TarifaIva = c.TarifaIva;
        t.CondicionVenta = c.CondicionVenta; t.Ambiente = c.Ambiente;
        Auditar("Configuración tributaria", "Actualización", t.IdentificacionEmisor);
        Exito("Configuración guardada para futuras emisiones. Los comprobantes históricos conservan la información con la que se emitieron.");
        return RedirectToAction(nameof(Configuracion));
    }

    // ---------- HU-027 ----------
    public IActionResult Emitir(int? proyectoId)
    {
        ViewBag.Proyectos = Db.Proyectos.ToList();
        ViewBag.ProyectoId = proyectoId;
        ViewBag.Iva = Db.Tributaria.TarifaIva;
        if (proyectoId is > 0)
        {
            var p = Db.Proyecto(proyectoId.Value)!;
            ViewBag.Cliente = Db.Cliente(p.ClienteId);
            ViewBag.Cargos = Db.Cargos.Where(c => c.ProyectoId == proyectoId).OrderBy(c => c.Fecha).ToList();
        }
        var vigentes = Db.Comprobantes.Where(c => c.Estado != EstadoComprobante.Rechazado).Select(c => c.Id).ToHashSet();
        ViewBag.Facturados = Db.Cargos.Where(c => c.FacturaId is int f && vigentes.Contains(f)).Select(c => c.Id).ToHashSet();
        ViewBag.ConfigCompleta = Db.Tributaria.Completa;
        return View();
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Emitir(int proyectoId, int[] cargoIds)
    {
        var p = Db.Proyecto(proyectoId);
        if (p is null) return NotFound();
        var cliente = Db.Cliente(p.ClienteId)!;
        var faltantes = Faltantes(Db.Tributaria);
        if (faltantes.Count > 0) { Error("No se puede transmitir: falta " + string.Join(", ", faltantes) + " en la configuración tributaria."); return RedirectToAction(nameof(Emitir), new { proyectoId }); }
        // HU-006 esc. 2: datos fiscales del cliente
        if (!cliente.DatosFiscalesCompletos) { Error($"Complete los datos fiscales de {cliente.Nombre} (identificación, correo y código de actividad) antes de facturar."); return RedirectToAction("Editar", "Terceros", new { id = cliente.Id }); }
        if (cargoIds.Length == 0) { Error("Seleccione al menos un concepto por facturar."); return RedirectToAction(nameof(Emitir), new { proyectoId }); }

        Comprobante comp;
        lock (Candado)
        {
            var cargos = Db.Cargos.Where(c => cargoIds.Contains(c.Id) && c.ProyectoId == proyectoId).ToList();
            // HU-027 esc. 2: impedir doble facturación
            var yaFacturados = cargos.Where(c => c.FacturaId is int f && Db.Comprobantes.Any(x => x.Id == f && x.Estado != EstadoComprobante.Rechazado)).ToList();
            if (yaFacturados.Count > 0)
            {
                Error("Estos conceptos ya están vinculados a una factura vigente: " + string.Join(", ", yaFacturados.Select(c => c.Descripcion)) + ".");
                return RedirectToAction(nameof(Emitir), new { proyectoId });
            }
            var id = Db.SiguienteId(Db.Comprobantes, c => c.Id);
            var consecutivo = $"0010000101{id:0000000000}";
            var subtotal = cargos.Sum(c => c.Monto);
            comp = new Comprobante
            {
                Id = id, Consecutivo = consecutivo, ProyectoId = proyectoId, Emitido = DateTime.Now, Subtotal = subtotal,
                Iva = Math.Round(subtotal * Db.Tributaria.TarifaIva / 100m, 2), Estado = EstadoComprobante.Enviado,
                Clave = $"506{DateTime.Now:ddMMyy}000{Db.Tributaria.IdentificacionEmisor.Replace("-", "").PadLeft(9, '0')}{consecutivo}1{id:00000000}",
                CargoIds = cargos.Select(c => c.Id).ToList(), MensajeHacienda = "Recibido por Hacienda; en procesamiento."
            };
            foreach (var c in cargos) c.FacturaId = id;
            Db.Comprobantes.Add(comp);
        }
        Auditar("Comprobante", "Emisión autorizada por el propietario", comp.Consecutivo, Infraestructura.Formato.Colones(comp.Total));
        Exito($"Comprobante {comp.Consecutivo} generado, firmado y enviado a Hacienda. Consulte el estado para conocer la respuesta.");
        return RedirectToAction(nameof(Detalle), new { id = comp.Id });
    }

    public IActionResult Detalle(int id)
    {
        var c = Db.Comprobantes.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        var p = Db.Proyecto(c.ProyectoId)!;
        ViewBag.Proyecto = p; ViewBag.Cliente = Db.Cliente(p.ClienteId);
        ViewBag.Cargos = Db.Cargos.Where(x => c.CargoIds.Contains(x.Id)).ToList();
        ViewBag.Ajustes = Db.Comprobantes.Where(x => x.AjustaA == id).ToList();
        ViewBag.Original = c.AjustaA is int o ? Db.Comprobantes.FirstOrDefault(x => x.Id == o) : null;
        return View(c);
    }

    // ---------- HU-028 ----------
    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult ConsultarEstado(int id)
    {
        var c = Db.Comprobantes.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        // Se consulta por la misma clave: nunca se emite un segundo comprobante (esc. 3)
        if (c.Estado is EstadoComprobante.Enviado or EstadoComprobante.Pendiente)
        {
            c.Estado = EstadoComprobante.Aceptado;
            c.MensajeHacienda = $"Aceptado por el Ministerio de Hacienda ({DateTime.Now:dd/MM/yyyy HH:mm}).";
            Auditar("Comprobante", "Respuesta de Hacienda: aceptado", c.Consecutivo);
            Exito("Hacienda aceptó el comprobante. Se conservó la respuesta asociada.");
        }
        else Aviso($"Estado consultado por la clave {c.Clave[..12]}…: {c.Estado}. No se generó una nueva emisión.");
        return RedirectToAction(nameof(Detalle), new { id });
    }

    // ---------- HU-029 ----------
    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Ajuste(int id, string tipo, decimal monto, string motivo)
    {
        var o = Db.Comprobantes.FirstOrDefault(x => x.Id == id);
        if (o is null) return NotFound();
        if (string.IsNullOrWhiteSpace(motivo) || monto <= 0 || monto > o.Subtotal)
        {
            Error("Indique un motivo y un monto mayor que cero que no supere el subtotal del comprobante original.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        var nid = Db.SiguienteId(Db.Comprobantes, c => c.Id);
        var ajuste = new Comprobante
        {
            Id = nid, Tipo = tipo == "debito" ? "Nota de débito electrónica" : "Nota de crédito electrónica", Consecutivo = $"00100001{(tipo == "debito" ? "02" : "03")}{nid:0000000000}",
            Clave = $"506{DateTime.Now:ddMMyy}000{nid:000000000}AJ{nid:00000000}", ProyectoId = o.ProyectoId, Emitido = DateTime.Now, Subtotal = monto,
            Iva = Math.Round(monto * Db.Tributaria.TarifaIva / 100m, 2), Estado = EstadoComprobante.Enviado, AjustaA = o.Id, MensajeHacienda = $"Motivo: {motivo}"
        };
        Db.Comprobantes.Add(ajuste);
        Auditar("Comprobante", "Documento de ajuste", ajuste.Consecutivo, $"Ajusta {o.Consecutivo}: {motivo}");
        Exito($"{ajuste.Tipo} registrada y vinculada al comprobante {o.Consecutivo}. El original no se modificó.");
        return RedirectToAction(nameof(Detalle), new { id = nid });
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Entregar(int id)
    {
        var c = Db.Comprobantes.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        var cli = Db.Cliente(Db.Proyecto(c.ProyectoId)!.ClienteId)!;
        if (c.Estado != EstadoComprobante.Aceptado) { Error("Solo se entregan comprobantes aceptados por Hacienda."); return RedirectToAction(nameof(Detalle), new { id }); }
        if (string.IsNullOrWhiteSpace(cli.Correo))
        {
            c.Entrega = $"Fallo de envío ({DateTime.Now:dd/MM HH:mm}): el cliente no tiene correo registrado.";
            Error(c.Entrega);
        }
        else
        {
            c.Entrega = $"Enviado a {cli.Correo} el {DateTime.Now:dd/MM/yyyy HH:mm} (XML firmado, respuesta de Hacienda y PDF).";
            Exito(c.Entrega);
        }
        Auditar("Comprobante", "Entrega al receptor", c.Consecutivo, c.Entrega);
        return RedirectToAction(nameof(Detalle), new { id });
    }

    public IActionResult Xml(int id)
    {
        var c = Db.Comprobantes.FirstOrDefault(x => x.Id == id);
        if (c is null) return NotFound();
        var cli = Db.Cliente(Db.Proyecto(c.ProyectoId)!.ClienteId)!;
        var t = Db.Tributaria;
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<!-- Representación de demostración generada por la capa de presentación. El XML real se firma en MTAlvarado.Infrastructure (anexos v4.4). -->");
        sb.AppendLine("<FacturaElectronica xmlns=\"https://cdn.comprobanteselectronicos.go.cr/xml-schemas/v4.4/facturaElectronica\">");
        sb.AppendLine($"  <Clave>{c.Clave}</Clave>");
        sb.AppendLine($"  <CodigoActividad>{t.CodigoActividad}</CodigoActividad>");
        sb.AppendLine($"  <NumeroConsecutivo>{c.Consecutivo}</NumeroConsecutivo>");
        sb.AppendLine($"  <FechaEmision>{c.Emitido:yyyy-MM-ddTHH:mm:ss}-06:00</FechaEmision>");
        sb.AppendLine($"  <Emisor><Nombre>{t.NombreEmisor}</Nombre><Identificacion>{t.IdentificacionEmisor}</Identificacion></Emisor>");
        sb.AppendLine($"  <Receptor><Nombre>{System.Security.SecurityElement.Escape(cli.Nombre)}</Nombre><Identificacion>{cli.Identificacion}</Identificacion></Receptor>");
        sb.AppendLine($"  <CondicionVenta>{t.CondicionVenta}</CondicionVenta>");
        sb.AppendLine($"  <ResumenFactura><CodigoMoneda>{t.Moneda}</CodigoMoneda><TotalVenta>{c.Subtotal:F2}</TotalVenta><TotalImpuesto>{c.Iva:F2}</TotalImpuesto><TotalComprobante>{c.Total:F2}</TotalComprobante></ResumenFactura>");
        sb.AppendLine("</FacturaElectronica>");
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "application/xml", $"{c.Consecutivo}.xml");
    }

    private static List<string> Faltantes(ConfiguracionTributaria c)
    {
        var f = new List<string>();
        if (string.IsNullOrWhiteSpace(c.NombreEmisor)) f.Add("nombre del emisor");
        if (string.IsNullOrWhiteSpace(c.IdentificacionEmisor)) f.Add("identificación del emisor");
        if (string.IsNullOrWhiteSpace(c.CodigoActividad)) f.Add("código de actividad económica");
        if (string.IsNullOrWhiteSpace(c.CorreoEmisor)) f.Add("correo del emisor");
        if (c.TarifaIva < 0) f.Add("tarifa de IVA válida");
        return f;
    }
}
