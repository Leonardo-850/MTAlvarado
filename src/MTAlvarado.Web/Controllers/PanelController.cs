using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;

namespace MTAlvarado.Web.Controllers;

/// <summary>Panel principal: muestra solo las opciones permitidas al rol (HU-001 esc. 1).</summary>
[Authorize]
public class PanelController : BaseController
{
    public PanelController(IAlmacen db) : base(db) { }

    public IActionResult Index()
    {
        var hoy = Hoy;
        ViewBag.ReportesPendientes = Db.Reportes.Count(r => r.Estado == EstadoReporte.PendienteRevision);
        ViewBag.ReportesDevueltos = Db.Reportes.Count(r => r.Estado == EstadoReporte.Devuelto);
        ViewBag.ProyectosActivos = Db.Proyectos.Count(p => p.Estado == EstadoProyecto.Activo);
        ViewBag.PagosPorAprobar = Db.Pagos.Count(p => p.Estado == EstadoPago.EnPreparacion);
        ViewBag.CreditosVencidos = Db.Creditos.Count(c => c.EstadoAl(hoy) == EstadoCredito.Vencido);
        ViewBag.SaldoCartera = Db.Creditos.Sum(c => Math.Max(0, c.Saldo));
        ViewBag.ObligacionesProximas = Db.Obligaciones.Where(o => !o.Pagada && o.Vence <= hoy.AddDays(5)).OrderBy(o => o.Vence).ToList();
        ViewBag.AvisosFallidos = Db.Avisos.Count(a => a.Estado == EstadoAviso.Fallido);
        ViewBag.ComprobantesRechazados = Db.Comprobantes.Count(c => c.Estado == EstadoComprobante.Rechazado);
        ViewBag.UltimoRespaldo = Db.Respaldos.Where(r => r.Tipo == "Respaldo diario").OrderByDescending(r => r.Fecha).FirstOrDefault();
        ViewBag.Proveedores = Db.Terceros.Where(t => t.Tipo == TipoTercero.Proveedor).ToDictionary(t => t.Id, t => t.Nombre);
        return View();
    }
}
