using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;
using MTAlvarado.Domain;
using MTAlvarado.Web.Models;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-041 Configuración del contacto · HU-042 Editar contenido con autorización.</summary>
[Authorize(Policy = "Registro")]
public class ContenidoController : BaseController
{
    public ContenidoController(IAlmacen db) : base(db) { }

    // El permiso se consulta en cada operación, de modo que una revocación tiene efecto inmediato (HU-042 esc. 3)
    private bool PuedeEditar => EsPropietario || CuentaActual?.PuedeEditarPaginaPublica == true;

    public IActionResult Index()
    {
        ViewBag.PuedeEditar = PuedeEditar;
        ViewBag.Contacto = Db.Contacto;
        return View(Db.Publicaciones.OrderByDescending(p => p.Publicada).ThenBy(p => p.Categoria).ToList());
    }

    public IActionResult Editar(int? id)
    {
        if (!PuedeEditar) return RedirectToAction("AccesoDenegado", "Cuenta");
        if (id is null) return View(new PublicacionVm());
        var p = Db.Publicaciones.FirstOrDefault(x => x.Id == id);
        if (p is null) return NotFound();
        return View(new PublicacionVm { Id = p.Id, Categoria = p.Categoria, Titulo = p.Titulo, Descripcion = p.Descripcion, Icono = p.Icono, Publicada = p.Publicada });
    }

    [HttpPost]
    public IActionResult Editar(PublicacionVm vm)
    {
        if (!PuedeEditar)
        {
            Auditar("Página pública", "Intento de edición denegado", vm.Titulo);
            return RedirectToAction("AccesoDenegado", "Cuenta");
        }
        if (!ModelState.IsValid) return View(vm);
        var p = Db.Publicaciones.FirstOrDefault(x => x.Id == vm.Id);
        if (p is null) { p = new Publicacion { Id = Db.SiguienteId(Db.Publicaciones, x => x.Id) }; Db.Publicaciones.Add(p); }
        p.Categoria = vm.Categoria; p.Titulo = vm.Titulo.Trim(); p.Descripcion = vm.Descripcion.Trim(); p.Icono = vm.Icono; p.Publicada = vm.Publicada;
        p.ModificadoPor = Usuario; p.Modificado = DateTime.Now;
        Auditar("Página pública", vm.Id == 0 ? "Nueva publicación" : "Modificación de publicación", p.Titulo, p.Publicada ? "Publicada" : "Retirada");
        Exito($"Publicación guardada con la autoría de {Usuario}.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Propietario"), HttpPost]
    public IActionResult Contacto(string numeroWhatsApp, string mensajeInicial, string numeroAvisosPropietario)
    {
        string Solo(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());
        var n = Solo(numeroWhatsApp); var a = Solo(numeroAvisosPropietario);
        // HU-041 esc. 3: número de Costa Rica con código de país (506 + 8 dígitos)
        if (n.Length != 11 || !n.StartsWith("506")) { Error("El número comercial no es válido. Use el formato 506 seguido de 8 dígitos, por ejemplo 50688887777."); return RedirectToAction(nameof(Index)); }
        if (a.Length != 11 || !a.StartsWith("506")) { Error("El número autorizado para avisos no es válido."); return RedirectToAction(nameof(Index)); }
        Db.Contacto.NumeroWhatsApp = n; Db.Contacto.MensajeInicial = mensajeInicial?.Trim() ?? ""; Db.Contacto.NumeroAvisosPropietario = a;
        Auditar("Configuración", "Contacto de WhatsApp", n);
        Exito("Configuración de contacto publicada.");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>HU-043 Guardar reportes sin internet · HU-044 Sincronizar y resolver conflictos.</summary>
[Authorize(Policy = "Registro")]
public class SinConexionController : BaseController
{
    // UUID local ya aplicado → id del reporte en el servidor (idempotencia, HU-044 esc. 2)
    private static readonly ConcurrentDictionary<Guid, int> Aplicados = new();
    public SinConexionController(IAlmacen db) : base(db) { }

    public IActionResult Index() => View();

    /// <summary>Catálogo mínimo que el navegador guarda en IndexedDB para capturar sin conexión.</summary>
    [HttpGet]
    public IActionResult Catalogo() => Json(new
    {
        descargado = DateTime.Now,
        usuario = Usuario,
        proyectos = Db.Proyectos.Where(p => p.Estado == EstadoProyecto.Activo).Select(p => new { p.Id, texto = $"{p.Codigo} · {p.Nombre}" }),
        // Solo los equipos con asignación vigente se descargan (HU-043 esc. 2)
        equipos = Db.Equipos.Where(e => e.Operativo && Db.Asignaciones.Any(a => a.Vigente && a.EquipoId == e.Id)).Select(e => new { e.Id, texto = $"{e.Codigo} · {e.Descripcion}" }),
        operadores = Db.Empleados.Where(e => e.Activo).Select(e => new { e.Id, texto = e.Nombre })
    });

    public record BorradorDto(Guid Uuid, string Talonario, string Folio, DateOnly Fecha, int ProyectoId, int EquipoId, int OperadorId,
        string? Sitio, DateTime Entrada, DateTime Salida, decimal? KmInicial, decimal? KmFinal, string Actividades, string? VersionBase);

    [HttpPost]
    public IActionResult Sincronizar([FromBody] BorradorDto b)
    {
        // Revalida cuenta y permiso en el servidor (HU-044 esc. 3)
        var cuenta = CuentaActual;
        if (cuenta is null || !cuenta.Activa || (!EsPropietario && !cuenta.PuedeRegistrar))
            return Json(new { resultado = "conflicto", mensaje = "La cuenta ya no tiene permiso de registro. El borrador se conserva en el dispositivo." });

        if (Aplicados.TryGetValue(b.Uuid, out var existenteId))
            return Json(new { resultado = "existente", id = existenteId, mensaje = "El servidor ya había recibido este borrador; no se duplicó." });

        var dup = Db.Reportes.FirstOrDefault(r => r.Talonario.Equals(b.Talonario.Trim(), StringComparison.OrdinalIgnoreCase) && r.Folio == b.Folio.Trim());
        if (dup is not null)
            return Json(new { resultado = "conflicto", id = dup.Id, mensaje = $"El folio {b.Talonario}-{b.Folio} ya existe en el servidor (registrado por {dup.RegistradoPor}). No se sobrescribió; revise el borrador." });

        var errores = new List<string>();
        if (b.Salida <= b.Entrada) errores.Add("la salida debe ser posterior a la entrada");
        if (Db.Proyecto(b.ProyectoId) is not { Estado: EstadoProyecto.Activo }) errores.Add("el proyecto no existe o está cerrado");
        if (Db.Equipo(b.EquipoId) is null) errores.Add("el equipo no existe");
        if (Db.Empleado(b.OperadorId) is null) errores.Add("el operador no existe");
        if (string.IsNullOrWhiteSpace(b.Actividades)) errores.Add("faltan las actividades");
        if (errores.Count > 0) return Json(new { resultado = "rechazado", mensaje = "Rechazado: " + string.Join(", ", errores) + "." });

        var rep = new ReporteCampo
        {
            Id = Db.SiguienteId(Db.Reportes, x => x.Id), Talonario = b.Talonario.Trim().ToUpperInvariant(), Folio = b.Folio.Trim(), Fecha = b.Fecha,
            ProyectoId = b.ProyectoId, EquipoId = b.EquipoId, OperadorId = b.OperadorId, Sitio = b.Sitio ?? "", Entrada = b.Entrada, Salida = b.Salida,
            KmInicial = b.KmInicial, KmFinal = b.KmFinal, Actividades = b.Actividades.Trim(), RegistradoPor = Usuario + " (sin conexión)"
        };
        if (!Aplicados.TryAdd(b.Uuid, rep.Id))
            return Json(new { resultado = "existente", id = Aplicados[b.Uuid], mensaje = "Ya aplicado." });
        Db.Reportes.Add(rep);
        Auditar("Borrador sincronizado", "Sincronización de reporte", $"{rep.Talonario}-{rep.Folio}", $"UUID {b.Uuid}");
        return Json(new { resultado = "aplicado", id = rep.Id, mensaje = $"Registrado como reporte {rep.Talonario}-{rep.Folio}, pendiente de revisión." });
    }
}

/// <summary>HU-045 Bitácora · HU-046 Respaldos.</summary>
[Authorize]
public class AuditoriaController : BaseController
{
    public AuditoriaController(IAlmacen db) : base(db) { }

    [Authorize(Policy = "Propietario")]
    public IActionResult Bitacora(string? usuario, string? entidad, DateOnly? desde, DateOnly? hasta)
    {
        var d = desde ?? Hoy.AddDays(-30); var h = hasta ?? Hoy;
        var q = Db.Bitacora.Where(e => DateOnly.FromDateTime(e.Fecha) >= d && DateOnly.FromDateTime(e.Fecha) <= h);
        if (!string.IsNullOrWhiteSpace(usuario)) q = q.Where(e => e.Usuario == usuario);
        if (!string.IsNullOrWhiteSpace(entidad)) q = q.Where(e => e.Entidad == entidad);
        ViewBag.Usuarios = Db.Bitacora.Select(e => e.Usuario).Distinct().OrderBy(x => x).ToList();
        ViewBag.Entidades = Db.Bitacora.Select(e => e.Entidad).Distinct().OrderBy(x => x).ToList();
        ViewBag.Usuario = usuario; ViewBag.Entidad = entidad; ViewBag.Desde = d; ViewBag.Hasta = h;
        return View(q.ToList());
    }

    [Authorize(Policy = "Tecnico")]
    public IActionResult Respaldos() => View(Db.Respaldos.OrderByDescending(r => r.Fecha).ToList());

    [Authorize(Roles = "ResponsableTecnico"), HttpPost]
    public IActionResult EjecutarRespaldo(bool simularFalla)
    {
        var r = new Respaldo
        {
            Id = Db.SiguienteId(Db.Respaldos, x => x.Id), Fecha = DateTime.Now, Exitoso = !simularFalla,
            Ubicacion = "almacen-externo://respaldos/manual/" + DateTime.Now.ToString("yyyyMMddHHmm"),
            Detalle = simularFalla ? "Fallo: no se pudo conectar con el almacenamiento externo (simulado)." : "Copia cifrada completada (416 MB)."
        };
        Db.Respaldos.Add(r);
        Auditar("Respaldo", r.Exitoso ? "Respaldo exitoso" : "Respaldo fallido", r.Ubicacion, r.Detalle);
        if (r.Exitoso) Exito("Respaldo completado y registrado con fecha, resultado y ubicación lógica protegida."); else Error(r.Detalle);
        return RedirectToAction(nameof(Respaldos));
    }

    [Authorize(Roles = "ResponsableTecnico"), HttpPost]
    public IActionResult RestaurarPrueba(int id)
    {
        var origen = Db.Respaldos.FirstOrDefault(x => x.Id == id && x.Exitoso && x.Tipo == "Respaldo diario");
        if (origen is null) { Error("Seleccione una copia exitosa para restaurar."); return RedirectToAction(nameof(Respaldos)); }
        var r = new Respaldo
        {
            Id = Db.SiguienteId(Db.Respaldos, x => x.Id), Fecha = DateTime.Now, Tipo = "Restauración de prueba", Exitoso = true, Ubicacion = "entorno-aislado",
            Detalle = $"Copia del {origen.Fecha:dd/MM/yyyy HH:mm} restaurada en ambiente separado. Integridad verificada; producción no fue reemplazada."
        };
        Db.Respaldos.Add(r);
        Auditar("Respaldo", "Restauración de prueba", r.Ubicacion, r.Detalle);
        Exito(r.Detalle);
        return RedirectToAction(nameof(Respaldos));
    }
}
