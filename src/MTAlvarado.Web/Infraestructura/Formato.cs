using System.Globalization;
using Microsoft.AspNetCore.Html;
using System.Text.Encodings.Web;

namespace MTAlvarado.Web.Infraestructura;

/// <summary>Formato de presentación para Costa Rica (moneda, fechas completas y estados con etiqueta textual).</summary>
public static class Formato
{
    private static readonly CultureInfo Cr = CultureInfo.GetCultureInfo("es-CR");

    public static string Colones(decimal monto) => "₡" + monto.ToString("#,##0.00", Cr);
    public static string Numero(decimal n) => n.ToString("#,##0.##", Cr);
    public static string Horas(decimal h) => h.ToString("0.##", Cr) + " h";
    public static string Fecha(DateOnly d) => d.ToString("dd/MM/yyyy", Cr);
    public static string Fecha(DateTime d) => d.ToString("dd/MM/yyyy", Cr);
    public static string FechaHora(DateTime d) => d.ToString("dd/MM/yyyy HH:mm", Cr);
    public static string FechaLarga(DateOnly d) => d.ToString("dddd d 'de' MMMM 'de' yyyy", Cr);
    public static string Iso(DateTime d) => d.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Etiqueta de estado: siempre muestra texto además del color (DN01, Datos de diseño).</summary>
    public static IHtmlContent Estado(string texto, string tipo = "neutro") =>
        new HtmlString($"<span class=\"estado estado-{tipo}\">{HtmlEncoder.Default.Encode(texto)}</span>");

    public static IHtmlContent Estado(Enum valor)
    {
        var (texto, tipo) = valor.ToString() switch
        {
            "PendienteRevision" => ("Pendiente de revisión", "pendiente"),
            "Pendiente" => ("Pendiente", "pendiente"),
            "Programado" => ("Programado", "pendiente"),
            "EnPreparacion" => ("En preparación", "pendiente"),
            "Aprobado" => ("Aprobado", "aprobado"),
            "Aceptado" => ("Aceptado", "aprobado"),
            "Pagado" => ("Pagado", "aprobado"),
            "Entregado" => ("Entregado", "aprobado"),
            "Enviado" => ("Enviado", "info"),
            "Vigente" => ("Vigente", "info"),
            "Activo" => ("Activo", "aprobado"),
            "Cerrado" => ("Cerrado", "neutro"),
            "Cancelado" => ("Cancelado", "neutro"),
            "Devuelto" => ("Devuelto", "rechazado"),
            "Rechazado" => ("Rechazado", "rechazado"),
            "Fallido" => ("Fallido", "rechazado"),
            "Vencido" => ("Vencido", "rechazado"),
            var otro => (otro, "neutro")
        };
        return Estado(texto, tipo);
    }
}
