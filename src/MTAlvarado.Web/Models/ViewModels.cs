using System.ComponentModel.DataAnnotations;
using MTAlvarado.Domain;

namespace MTAlvarado.Web.Models;

public class LoginVm
{
    [Required(ErrorMessage = "Ingrese el correo."), EmailAddress(ErrorMessage = "Correo no válido."), Display(Name = "Correo electrónico")]
    public string Correo { get; set; } = "";
    [Required(ErrorMessage = "Ingrese la contraseña."), DataType(DataType.Password), Display(Name = "Contraseña")]
    public string Contrasena { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class RecuperarVm
{
    [Required(ErrorMessage = "Ingrese el correo."), EmailAddress(ErrorMessage = "Correo no válido."), Display(Name = "Correo registrado")]
    public string Correo { get; set; } = "";
}

public class RestablecerVm
{
    [Required] public string Correo { get; set; } = "";
    [Required(ErrorMessage = "Ingrese el código."), Display(Name = "Código de verificación")]
    public string Codigo { get; set; } = "";
    [Required(ErrorMessage = "Ingrese la nueva contraseña."), MinLength(8, ErrorMessage = "Mínimo 8 caracteres."), DataType(DataType.Password), Display(Name = "Nueva contraseña")]
    public string NuevaContrasena { get; set; } = "";
    [Compare(nameof(NuevaContrasena), ErrorMessage = "Las contraseñas no coinciden."), DataType(DataType.Password), Display(Name = "Confirmar contraseña")]
    public string Confirmacion { get; set; } = "";
}

public class CuentaVm
{
    [Required(ErrorMessage = "Requerido."), Display(Name = "Identificación")] public string Identificacion { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Nombre completo")] public string Nombre { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), EmailAddress, Display(Name = "Correo")] public string Correo { get; set; } = "";
    [Required, Display(Name = "Rol")] public Rol Rol { get; set; } = Rol.Secretaria;
    [Required(ErrorMessage = "Requerido."), MinLength(8, ErrorMessage = "Mínimo 8 caracteres."), DataType(DataType.Password), Display(Name = "Contraseña temporal")]
    public string Contrasena { get; set; } = "";
}

public class EmpleadoVm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Requerido."), Display(Name = "Identificación")] public string Identificacion { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Nombre completo")] public string Nombre { get; set; } = "";
    [Display(Name = "Teléfono")] public string Telefono { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Puesto o labor")] public string Puesto { get; set; } = "";
    [Display(Name = "Equipo habitual")] public string? EquipoHabitual { get; set; }
    [Required, Range(1, 10_000_000, ErrorMessage = "Debe ser mayor que cero."), Display(Name = "Salario base semanal (₡)")] public decimal SalarioBaseSemanal { get; set; }
    [Required, Range(1, 72), Display(Name = "Jornada pactada (h/semana)")] public int JornadaSemanalHoras { get; set; } = 48;
    [Display(Name = "Vigente desde")] public DateOnly VigenteDesde { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public bool Activo { get; set; } = true;
}

public class TerceroVm
{
    [Required] public TipoTercero Tipo { get; set; }
    [Required(ErrorMessage = "Requerido."), Display(Name = "Identificación")] public string Identificacion { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Nombre o razón social")] public string Nombre { get; set; } = "";
    [Display(Name = "Teléfono")] public string Telefono { get; set; } = "";
    [EmailAddress(ErrorMessage = "Correo no válido."), Display(Name = "Correo para comprobantes")] public string Correo { get; set; } = "";
    [Display(Name = "Dirección")] public string Direccion { get; set; } = "";
    [Display(Name = "Código de actividad económica")] public string? CodigoActividad { get; set; }
}

public class EquipoVm
{
    [Required(ErrorMessage = "Requerido."), Display(Name = "Código interno")] public string Codigo { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Descripción")] public string Descripcion { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Tipo")] public string Tipo { get; set; } = "";
    [Range(0.01, 10_000_000, ErrorMessage = "La tarifa debe ser mayor que cero."), Display(Name = "Tarifa por hora (₡)")] public decimal TarifaHora { get; set; }
}

public class ProyectoVm
{
    [Required(ErrorMessage = "Requerido."), Display(Name = "Nombre del proyecto")] public string Nombre { get; set; } = "";
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el cliente."), Display(Name = "Cliente")] public int ClienteId { get; set; }
    [Required(ErrorMessage = "Indique la ubicación."), Display(Name = "Ubicación")] public string Ubicacion { get; set; } = "";
    [Display(Name = "Fecha de inicio")] public DateOnly Inicio { get; set; } = DateOnly.FromDateTime(DateTime.Today);
}

public class AsignacionVm
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el proyecto."), Display(Name = "Proyecto")] public int ProyectoId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el equipo."), Display(Name = "Equipo")] public int EquipoId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el operador."), Display(Name = "Operador")] public int OperadorId { get; set; }
    [Display(Name = "Desde")] public DateTime Desde { get; set; } = DateTime.Today.AddDays(1).AddHours(7);
    [Display(Name = "Hasta")] public DateTime Hasta { get; set; } = DateTime.Today.AddDays(1).AddHours(17);
}

public class ReporteVm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Requerido."), Display(Name = "Talonario")] public string Talonario { get; set; } = "A";
    [Required(ErrorMessage = "Requerido."), Display(Name = "Folio")] public string Folio { get; set; } = "";
    [Display(Name = "Fecha del reporte")] public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el proyecto."), Display(Name = "Proyecto")] public int ProyectoId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el equipo."), Display(Name = "Equipo")] public int EquipoId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el operador."), Display(Name = "Operador")] public int OperadorId { get; set; }
    [Display(Name = "Sitio de trabajo")] public string Sitio { get; set; } = "";
    [Display(Name = "Entrada (fecha y hora)")] public DateTime Entrada { get; set; } = DateTime.Today.AddHours(7);
    [Display(Name = "Salida (fecha y hora)")] public DateTime Salida { get; set; } = DateTime.Today.AddHours(16);
    [Display(Name = "Horómetro inicial")] public decimal? HorometroInicial { get; set; }
    [Display(Name = "Horómetro final")] public decimal? HorometroFinal { get; set; }
    [Display(Name = "Kilometraje inicial")] public decimal? KmInicial { get; set; }
    [Display(Name = "Kilometraje final")] public decimal? KmFinal { get; set; }
    [Required(ErrorMessage = "Describa las actividades."), Display(Name = "Actividades realizadas")] public string Actividades { get; set; } = "";
    [Display(Name = "Motivo de la corrección")] public string? Motivo { get; set; }
    public bool ConfirmarRelacion { get; set; }
}

public class MaterialEnvioVm
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el proyecto."), Display(Name = "Proyecto")] public int ProyectoId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el material."), Display(Name = "Material")] public int MaterialId { get; set; }
    [Range(0.01, 100000, ErrorMessage = "La cantidad debe ser positiva."), Display(Name = "Cantidad (m³)")] public decimal Cantidad { get; set; }
    [Range(0, 10000, ErrorMessage = "La distancia no puede ser negativa."), Display(Name = "Distancia facturable (km)")] public decimal KmFacturables { get; set; }
    [Display(Name = "Fecha de entrega")] public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);
}

public class ObligacionVm
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione el proveedor."), Display(Name = "Proveedor")] public int ProveedorId { get; set; }
    [Required(ErrorMessage = "Requerido."), Display(Name = "Número de factura")] public string NumeroFactura { get; set; } = "";
    [Display(Name = "Tipo")] public TipoObligacion Tipo { get; set; }
    [Required(ErrorMessage = "Requerido."), Display(Name = "Vehículo o equipo")] public string Vehiculo { get; set; } = "";
    [Display(Name = "Fecha de factura")] public DateOnly Fecha { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [Display(Name = "Fecha de vencimiento")] public DateOnly Vence { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(15));
    [Range(0.01, 100_000_000, ErrorMessage = "El monto debe ser mayor que cero."), Display(Name = "Monto (₡)")] public decimal Monto { get; set; }
}

public class PublicacionVm
{
    public int Id { get; set; }
    [Display(Name = "Categoría")] public string Categoria { get; set; } = "Servicio";
    [Required(ErrorMessage = "Requerido."), StringLength(80), Display(Name = "Título")] public string Titulo { get; set; } = "";
    [Required(ErrorMessage = "Requerido."), StringLength(400), Display(Name = "Descripción")] public string Descripcion { get; set; } = "";
    [Display(Name = "Imagen (ícono)")] public string Icono { get; set; } = "excavadora";
    [Display(Name = "Publicada")] public bool Publicada { get; set; } = true;
}
