namespace MTAlvarado.Domain;

// ===== Acceso y permisos (HU-001 a HU-004) =====
public enum Rol { Propietario, Secretaria, ResponsableTecnico }

public class Cuenta
{
    public int Id { get; set; }
    public string Identificacion { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Correo { get; set; } = "";
    public string Contrasena { get; set; } = "";
    public Rol Rol { get; set; }
    public bool Activa { get; set; } = true;
    public bool PuedeRegistrar { get; set; } = true;
    public bool PuedeEditarPaginaPublica { get; set; }
    public DateTime Creada { get; set; } = DateTime.Now;
}

// ===== Datos maestros y tarifas (HU-005 a HU-008) =====
public class Empleado
{
    public int Id { get; set; }
    public string Identificacion { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Puesto { get; set; } = "";
    public string? EquipoHabitual { get; set; }
    public decimal SalarioBaseSemanal { get; set; }
    public int JornadaSemanalHoras { get; set; } = 48;
    public bool Activo { get; set; } = true;
    public List<VigenciaSalarial> HistorialSalarial { get; set; } = new();
}

public record VigenciaSalarial(DateOnly Desde, decimal SalarioSemanal);

public enum TipoTercero { Cliente, Proveedor }

public class Tercero
{
    public int Id { get; set; }
    public TipoTercero Tipo { get; set; }
    public string Identificacion { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Correo { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string? CodigoActividad { get; set; }
    public bool Activo { get; set; } = true;
    public bool CreditoAutorizado { get; set; }
    public bool DatosFiscalesCompletos =>
        !string.IsNullOrWhiteSpace(Identificacion) && !string.IsNullOrWhiteSpace(Correo) &&
        !string.IsNullOrWhiteSpace(CodigoActividad);
}

public class Equipo
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Tipo { get; set; } = "";
    public bool Operativo { get; set; } = true;
    public decimal TarifaHora { get; set; }
    public List<VigenciaTarifa> HistorialTarifas { get; set; } = new();
}

public record VigenciaTarifa(DateOnly Desde, decimal Valor);

public class PrecioMaterial
{
    public int Id { get; set; }
    public string Material { get; set; } = "";
    public string Unidad { get; set; } = "m³";
    public decimal PrecioUnidad { get; set; }
    public DateOnly VigenteDesde { get; set; }
}

public class TarifaTransporte
{
    public decimal PorKilometro { get; set; } = 1000m;
    public DateOnly VigenteDesde { get; set; }
}

// ===== Proyectos y asignaciones (HU-009 a HU-012) =====
public enum EstadoProyecto { Activo, Cerrado }

public class Proyecto
{
    public int Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public int ClienteId { get; set; }
    public string Ubicacion { get; set; } = "";
    public DateOnly Inicio { get; set; }
    public EstadoProyecto Estado { get; set; } = EstadoProyecto.Activo;
    public DateTime? CerradoEl { get; set; }
}

public class Asignacion
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public int EquipoId { get; set; }
    public int OperadorId { get; set; }
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public int? ReemplazaA { get; set; }
    public bool Vigente { get; set; } = true;
}

// ===== Reportes de campo (HU-013 a HU-016) =====
public enum EstadoReporte { PendienteRevision, Aprobado, Devuelto }

public class ReporteCampo
{
    public int Id { get; set; }
    public string Talonario { get; set; } = "A";
    public string Folio { get; set; } = "";
    public DateOnly Fecha { get; set; }
    public int ProyectoId { get; set; }
    public int EquipoId { get; set; }
    public int OperadorId { get; set; }
    public string Sitio { get; set; } = "";
    public DateTime Entrada { get; set; }
    public DateTime Salida { get; set; }
    public decimal? HorometroInicial { get; set; }
    public decimal? HorometroFinal { get; set; }
    public decimal? KmInicial { get; set; }
    public decimal? KmFinal { get; set; }
    public string Actividades { get; set; } = "";
    public EstadoReporte Estado { get; set; } = EstadoReporte.PendienteRevision;
    public string? Observacion { get; set; }
    public string? AprobadoPor { get; set; }
    public DateTime? AprobadoEl { get; set; }
    public string RegistradoPor { get; set; } = "";
    public List<VersionReporte> Versiones { get; set; } = new();
    public decimal HorasLaborales => Calculos.HorasEntre(Entrada, Salida);
    public decimal? KmControl => KmFinal.HasValue && KmInicial.HasValue ? KmFinal - KmInicial : null;
}

public record VersionReporte(DateTime Fecha, string Usuario, DateTime Entrada, DateTime Salida, string Motivo);

// ===== Pagos (HU-017 a HU-021) =====
public class ReglaPago
{
    public int Id { get; set; }
    public DateOnly VigenteDesde { get; set; }
    public decimal DivisorHoras { get; set; } = 48m;
    public decimal LimiteDiario { get; set; } = 8m;
    public decimal LimiteSemanal { get; set; } = 48m;
    public decimal FactorHoraExtra { get; set; } = 1.5m;
    public decimal PorcentajeCcssObrero { get; set; } = 10.67m;
    /// <summary>Factor para feriados. Nulo = regla no configurada; el cálculo con feriados se bloquea (HU-018 esc. 3).</summary>
    public decimal? FactorFeriado { get; set; }
    public bool ValidadaPorPropietario { get; set; }
    public string Fuente { get; set; } = "";
}

public enum EstadoPago { EnPreparacion, Aprobado, Pagado }

public class PagoEmpleado
{
    public int Id { get; set; }
    public int EmpleadoId { get; set; }
    public DateOnly SemanaInicio { get; set; }
    public decimal SalarioBase { get; set; }
    public decimal TarifaOrdinaria { get; set; }
    public decimal HorasExtra { get; set; }
    public decimal MontoExtra { get; set; }
    public decimal Adicional { get; set; }
    public decimal DeduccionCcss { get; set; }
    public decimal CuotaAnticipo { get; set; }
    public decimal OtrasDeducciones { get; set; }
    public decimal HorasAprobadas { get; set; }
    public int ReglaId { get; set; }
    public decimal Bruto => SalarioBase + MontoExtra + Adicional;
    public decimal Neto => Bruto - DeduccionCcss - CuotaAnticipo - OtrasDeducciones;
    public EstadoPago Estado { get; set; } = EstadoPago.EnPreparacion;
    public string? AprobadoPor { get; set; }
    public DateTime? PagadoEl { get; set; }
    public string? MedioPago { get; set; }
    public string? Referencia { get; set; }
}

public class Anticipo
{
    public int Id { get; set; }
    public int EmpleadoId { get; set; }
    public decimal MontoAutorizado { get; set; }
    public decimal Saldo { get; set; }
    public decimal CuotaSemanal { get; set; }
    public DateOnly Autorizado { get; set; }
}

// ===== Cargos y cortes (HU-022 a HU-025) =====
public enum TipoCargo { Maquinaria, Material, Envio }

public class Cargo
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public TipoCargo Tipo { get; set; }
    public DateOnly Fecha { get; set; }
    public string Descripcion { get; set; } = "";
    public decimal Cantidad { get; set; }
    public string Unidad { get; set; } = "";
    public decimal PrecioUnitario { get; set; }
    public decimal Monto => Math.Round(Cantidad * PrecioUnitario, 2);
    public int? ReporteId { get; set; }
    public int? FacturaId { get; set; }
    public int? CorteId { get; set; }
}

public class Corte
{
    public int Id { get; set; }
    public int ProyectoId { get; set; }
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal MontoPeriodo { get; set; }
    public decimal Acumulado { get; set; }
    public DateTime Generado { get; set; }
}

// ===== Facturación electrónica (HU-026 a HU-029) =====
public class ConfiguracionTributaria
{
    public string NombreEmisor { get; set; } = "Movimiento de Tierra Alvarado";
    public string IdentificacionEmisor { get; set; } = "2-0669-0055";
    public string TipoIdentificacion { get; set; } = "Física";
    public string CodigoActividad { get; set; } = "";
    public string CorreoEmisor { get; set; } = "facturacion@mtalvarado.cr";
    public string Moneda { get; set; } = "CRC";
    public decimal TarifaIva { get; set; } = 13m;
    public string CondicionVenta { get; set; } = "Contado";
    public string Ambiente { get; set; } = "Pruebas";
    public bool Completa => !string.IsNullOrWhiteSpace(CodigoActividad) && !string.IsNullOrWhiteSpace(IdentificacionEmisor);
}

public enum EstadoComprobante { Pendiente, Enviado, Aceptado, Rechazado }

public class Comprobante
{
    public int Id { get; set; }
    public string Clave { get; set; } = "";
    public string Consecutivo { get; set; } = "";
    public string Tipo { get; set; } = "Factura electrónica";
    public int ProyectoId { get; set; }
    public DateTime Emitido { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Iva { get; set; }
    public decimal Total => Subtotal + Iva;
    public EstadoComprobante Estado { get; set; }
    public string? MensajeHacienda { get; set; }
    public int? AjustaA { get; set; }
    public string? Entrega { get; set; }
    public List<int> CargoIds { get; set; } = new();
}

// ===== Créditos (HU-030 a HU-033) =====
public enum EstadoCredito { Vigente, Vencido, Cancelado }

public class Credito
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public int? ProyectoId { get; set; }
    public string Origen { get; set; } = "";
    public decimal Monto { get; set; }
    public DateOnly Autorizado { get; set; }
    public DateOnly Vence { get; set; }
    public List<Abono> Abonos { get; set; } = new();
    public decimal Saldo => Monto - Abonos.Where(a => !a.Revertido).Sum(a => a.Monto);
    public EstadoCredito EstadoAl(DateOnly hoy) =>
        Saldo <= 0 ? EstadoCredito.Cancelado : hoy > Vence ? EstadoCredito.Vencido : EstadoCredito.Vigente;
}

public class Abono
{
    public int Id { get; set; }
    public DateOnly Fecha { get; set; }
    public decimal Monto { get; set; }
    public string Medio { get; set; } = "";
    public string Constancia { get; set; } = "";
    public bool Revertido { get; set; }
    public string? MotivoReversion { get; set; }
    public string RegistradoPor { get; set; } = "";
}

// ===== Combustible y aceites (HU-034 a HU-036) =====
public enum TipoObligacion { Combustible, Aceites }

public class Obligacion
{
    public int Id { get; set; }
    public int ProveedorId { get; set; }
    public string NumeroFactura { get; set; } = "";
    public TipoObligacion Tipo { get; set; }
    public string Vehiculo { get; set; } = "";
    public DateOnly Fecha { get; set; }
    public DateOnly Vence { get; set; }
    public decimal Monto { get; set; }
    public bool Pagada { get; set; }
    public DateOnly? PagadaEl { get; set; }
    public string? Respaldo { get; set; }
    public string? Observacion { get; set; }
}

// ===== Recordatorios (HU-037 a HU-039) =====
public enum EstadoAviso { Programado, Enviado, Entregado, Fallido, Cancelado }

public class Aviso
{
    public int Id { get; set; }
    public int ObligacionId { get; set; }
    public DateOnly Fecha { get; set; }
    public string Franja { get; set; } = "06:30";
    public EstadoAviso Estado { get; set; }
    public string? IdExterno { get; set; }
    public string? Detalle { get; set; }
    public int Intentos { get; set; }
}

// ===== Página pública (HU-040 a HU-042) =====
public class Publicacion
{
    public int Id { get; set; }
    public string Categoria { get; set; } = "Servicio";
    public string Titulo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Icono { get; set; } = "excavadora";
    public bool Publicada { get; set; } = true;
    public string ModificadoPor { get; set; } = "";
    public DateTime Modificado { get; set; }
}

public class ConfiguracionContacto
{
    public string NumeroWhatsApp { get; set; } = "50688887777";
    public string MensajeInicial { get; set; } = "Hola, quisiera consultar por los servicios de MT Alvarado.";
    public string NumeroAvisosPropietario { get; set; } = "50688887777";
}

// ===== Auditoría y continuidad (HU-045 a HU-046) =====
public record EventoBitacora(DateTime Fecha, string Usuario, string Entidad, string Accion, string Referencia, string Detalle);

public class Respaldo
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = "Respaldo diario";
    public bool Exitoso { get; set; }
    public string Ubicacion { get; set; } = "";
    public string Detalle { get; set; } = "";
}
