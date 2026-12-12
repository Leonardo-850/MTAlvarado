using MTAlvarado.Domain;

namespace MTAlvarado.Application;

/// <summary>
/// Contrato de almacenamiento que consume la capa de presentación.
/// En esta entrega (DN02, capa de presentación) lo implementa un almacén en memoria con datos ficticios;
/// en la siguiente fase lo implementará EF Core 10 + PostgreSQL 17 sin cambiar las vistas.
/// </summary>
public interface IAlmacen
{
    List<Cuenta> Cuentas { get; }
    List<Empleado> Empleados { get; }
    List<Tercero> Terceros { get; }
    List<Equipo> Equipos { get; }
    List<PrecioMaterial> Materiales { get; }
    TarifaTransporte Transporte { get; }
    List<Proyecto> Proyectos { get; }
    List<Asignacion> Asignaciones { get; }
    List<ReporteCampo> Reportes { get; }
    List<ReglaPago> ReglasPago { get; }
    List<PagoEmpleado> Pagos { get; }
    List<Anticipo> Anticipos { get; }
    List<Cargo> Cargos { get; }
    List<Corte> Cortes { get; }
    ConfiguracionTributaria Tributaria { get; }
    List<Comprobante> Comprobantes { get; }
    List<Credito> Creditos { get; }
    List<Obligacion> Obligaciones { get; }
    List<Aviso> Avisos { get; }
    List<Publicacion> Publicaciones { get; }
    ConfiguracionContacto Contacto { get; }
    List<EventoBitacora> Bitacora { get; }
    List<Respaldo> Respaldos { get; }

    int SiguienteId<T>(List<T> lista, Func<T, int> id);
    void Auditar(string usuario, string entidad, string accion, string referencia, string detalle = "");

    // Ayudas de consulta usadas por varias vistas
    Tercero? Cliente(int id) => Terceros.FirstOrDefault(t => t.Id == id);
    Proyecto? Proyecto(int id) => Proyectos.FirstOrDefault(p => p.Id == id);
    Equipo? Equipo(int id) => Equipos.FirstOrDefault(e => e.Id == id);
    Empleado? Empleado(int id) => Empleados.FirstOrDefault(e => e.Id == id);
}
