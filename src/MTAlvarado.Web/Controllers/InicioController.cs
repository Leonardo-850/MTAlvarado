using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MTAlvarado.Application;

namespace MTAlvarado.Web.Controllers;

/// <summary>HU-040 Consultar información comercial · HU-041 Contactar mediante WhatsApp.</summary>
[AllowAnonymous]
public class InicioController : BaseController
{
    public InicioController(IAlmacen db) : base(db) { }

    public IActionResult Index()
    {
        // Solo contenido publicado (HU-040 esc. 3). No incluye datos administrativos (esc. 2).
        ViewBag.Publicaciones = Db.Publicaciones.Where(p => p.Publicada).OrderBy(p => p.Categoria).ThenBy(p => p.Id).ToList();
        ViewBag.EnlaceWhatsApp = EnlaceWhatsApp();
        return View();
    }

    public IActionResult Error() => View();

    private string? EnlaceWhatsApp()
    {
        var numero = new string(Db.Contacto.NumeroWhatsApp.Where(char.IsDigit).ToArray());
        if (numero.Length < 11) return null;
        // Enlace wa.me iniciado por el visitante; no crea proyectos ni asignaciones (HU-041 esc. 2)
        return $"https://wa.me/{numero}?text={Uri.EscapeDataString(Db.Contacto.MensajeInicial)}";
    }
}
