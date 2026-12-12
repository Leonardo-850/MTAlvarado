using MTAlvarado.Application;
using MTAlvarado.Domain;

namespace MTAlvarado.Infrastructure;

/// <summary>
/// Almacén en memoria con datos ficticios para la demostración de la capa de presentación.
/// Se reinicia cada vez que se levanta la aplicación.
/// </summary>
public class AlmacenEnMemoria : IAlmacen
{
    private readonly object _candado = new();

    public List<Cuenta> Cuentas { get; } = new();
    public List<Empleado> Empleados { get; } = new();
    public List<Tercero> Terceros { get; } = new();
    public List<Equipo> Equipos { get; } = new();
    public List<PrecioMaterial> Materiales { get; } = new();
    public TarifaTransporte Transporte { get; } = new();
    public List<Proyecto> Proyectos { get; } = new();
    public List<Asignacion> Asignaciones { get; } = new();
    public List<ReporteCampo> Reportes { get; } = new();
    public List<ReglaPago> ReglasPago { get; } = new();
    public List<PagoEmpleado> Pagos { get; } = new();
    public List<Anticipo> Anticipos { get; } = new();
    public List<Cargo> Cargos { get; } = new();
    public List<Corte> Cortes { get; } = new();
    public ConfiguracionTributaria Tributaria { get; } = new();
    public List<Comprobante> Comprobantes { get; } = new();
    public List<Credito> Creditos { get; } = new();
    public List<Obligacion> Obligaciones { get; } = new();
    public List<Aviso> Avisos { get; } = new();
    public List<Publicacion> Publicaciones { get; } = new();
    public ConfiguracionContacto Contacto { get; } = new();
    public List<EventoBitacora> Bitacora { get; } = new();
    public List<Respaldo> Respaldos { get; } = new();

    public int SiguienteId<T>(List<T> lista, Func<T, int> id)
    {
        lock (_candado) return lista.Count == 0 ? 1 : lista.Max(id) + 1;
    }

    public void Auditar(string usuario, string entidad, string accion, string referencia, string detalle = "")
    {
        lock (_candado) Bitacora.Insert(0, new EventoBitacora(DateTime.Now, usuario, entidad, accion, referencia, detalle));
    }

    public AlmacenEnMemoria() => Sembrar();

    private void Sembrar()
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var lunes = hoy.AddDays(-(((int)hoy.DayOfWeek + 6) % 7));
        DateTime H(DateOnly d, int h, int m = 0) => d.ToDateTime(new TimeOnly(h, m));

        // Cuentas (contraseñas de demostración; en producción las gestiona ASP.NET Core Identity con hash)
        Cuentas.AddRange(new[]
        {
            new Cuenta { Id = 1, Identificacion = "2-0669-0055", Nombre = "Maikol Alvarado Rojas", Correo = "propietario@mtalvarado.cr", Contrasena = "Demo2026!", Rol = Rol.Propietario, PuedeEditarPaginaPublica = true },
            new Cuenta { Id = 2, Identificacion = "7-0222-0333", Nombre = "Ana Solano Mora", Correo = "secretaria@mtalvarado.cr", Contrasena = "Demo2026!", Rol = Rol.Secretaria, PuedeEditarPaginaPublica = true },
            new Cuenta { Id = 3, Identificacion = "1-1111-2222", Nombre = "Soporte Técnico", Correo = "tecnico@mtalvarado.cr", Contrasena = "Demo2026!", Rol = Rol.ResponsableTecnico, PuedeRegistrar = false },
            new Cuenta { Id = 4, Identificacion = "7-0444-0555", Nombre = "Laura Brenes (anterior)", Correo = "lbrenes@mtalvarado.cr", Contrasena = "Demo2026!", Rol = Rol.Secretaria, Activa = false },
        });

        Empleados.AddRange(new[]
        {
            new Empleado { Id = 1, Identificacion = "2-0555-0101", Nombre = "Carlos Jiménez Vargas", Telefono = "8811-2233", Puesto = "Operador de excavadora", EquipoHabitual = "EX-01", SalarioBaseSemanal = 120000m, HistorialSalarial = { new(new DateOnly(2026, 1, 5), 110000m), new(new DateOnly(2026, 7, 6), 120000m) } },
            new Empleado { Id = 2, Identificacion = "2-0666-0202", Nombre = "Luis Rodríguez Mena", Telefono = "8822-3344", Puesto = "Chofer de vagoneta", EquipoHabitual = "VG-03", SalarioBaseSemanal = 105000m, HistorialSalarial = { new(new DateOnly(2026, 1, 5), 105000m) } },
            new Empleado { Id = 3, Identificacion = "7-0777-0303", Nombre = "José Alfaro Quesada", Telefono = "8833-4455", Puesto = "Operador de back hoe", EquipoHabitual = "BH-02", SalarioBaseSemanal = 115000m, HistorialSalarial = { new(new DateOnly(2026, 1, 5), 115000m) } },
            new Empleado { Id = 4, Identificacion = "2-0888-0404", Nombre = "Mario Castro Ulate", Telefono = "8844-5566", Puesto = "Operador de niveladora", EquipoHabitual = "NV-04", SalarioBaseSemanal = 118000m, HistorialSalarial = { new(new DateOnly(2026, 1, 5), 118000m) } },
        });

        Terceros.AddRange(new[]
        {
            new Tercero { Id = 1, Tipo = TipoTercero.Cliente, Identificacion = "3-101-456789", Nombre = "Constructora Valle Verde S.A.", Telefono = "2440-1122", Correo = "pagos@valleverde.cr", Direccion = "Grecia, Alajuela", CodigoActividad = "410001", CreditoAutorizado = true },
            new Tercero { Id = 2, Tipo = TipoTercero.Cliente, Identificacion = "2-0444-0987", Nombre = "Rosa Méndez Arias", Telefono = "8700-1234", Correo = "rmendez@correo.cr", Direccion = "Sarchí, Alajuela", CodigoActividad = null },
            new Tercero { Id = 3, Tipo = TipoTercero.Cliente, Identificacion = "3-102-334455", Nombre = "Agrícola Los Naranjos Ltda.", Telefono = "2450-9988", Correo = "admin@naranjos.cr", Direccion = "Naranjo, Alajuela", CodigoActividad = "011301", CreditoAutorizado = true },
            new Tercero { Id = 4, Tipo = TipoTercero.Proveedor, Identificacion = "3-101-111222", Nombre = "Servicentro La Guaria", Telefono = "2444-5566", Correo = "ventas@laguaria.cr", Direccion = "Grecia" },
            new Tercero { Id = 5, Tipo = TipoTercero.Proveedor, Identificacion = "3-101-333444", Nombre = "Lubricantes del Valle", Telefono = "2445-7788", Correo = "info@lubrivalle.cr", Direccion = "Alajuela" },
        });

        Equipos.AddRange(new[]
        {
            new Equipo { Id = 1, Codigo = "EX-01", Descripcion = "Excavadora CAT 320", Tipo = "Excavadora", TarifaHora = 35000m, HistorialTarifas = { new(new DateOnly(2026, 1, 1), 32000m), new(new DateOnly(2026, 9, 1), 35000m) } },
            new Equipo { Id = 2, Codigo = "BH-02", Descripcion = "Back hoe JCB 3CX", Tipo = "Back hoe", TarifaHora = 20000m, HistorialTarifas = { new(new DateOnly(2026, 1, 1), 20000m) } },
            new Equipo { Id = 3, Codigo = "VG-03", Descripcion = "Vagoneta Mack 12 m³", Tipo = "Vagoneta", TarifaHora = 18000m, HistorialTarifas = { new(new DateOnly(2026, 1, 1), 18000m) } },
            new Equipo { Id = 4, Codigo = "NV-04", Descripcion = "Niveladora CAT 120", Tipo = "Niveladora", TarifaHora = 30000m, HistorialTarifas = { new(new DateOnly(2026, 1, 1), 30000m) } },
            new Equipo { Id = 5, Codigo = "CM-05", Descripcion = "Compactadora Dynapac", Tipo = "Compactadora", TarifaHora = 22000m, Operativo = false, HistorialTarifas = { new(new DateOnly(2026, 1, 1), 22000m) } },
        });

        Materiales.AddRange(new[]
        {
            new PrecioMaterial { Id = 1, Material = "Lastre", PrecioUnidad = 10000m, VigenteDesde = new DateOnly(2026, 1, 1) },
            new PrecioMaterial { Id = 2, Material = "Arena", PrecioUnidad = 14000m, VigenteDesde = new DateOnly(2026, 1, 1) },
            new PrecioMaterial { Id = 3, Material = "Piedra cuarta", PrecioUnidad = 16000m, VigenteDesde = new DateOnly(2026, 1, 1) },
            new PrecioMaterial { Id = 4, Material = "Tierra negra", PrecioUnidad = 9000m, VigenteDesde = new DateOnly(2026, 1, 1) },
        });
        Transporte.PorKilometro = 1000m;
        Transporte.VigenteDesde = new DateOnly(2026, 1, 1);

        Proyectos.AddRange(new[]
        {
            new Proyecto { Id = 1, Codigo = "PRY-2026-001", Nombre = "Movimiento de tierra Condominio Valle Verde", ClienteId = 1, Ubicacion = "Grecia, Alajuela", Inicio = hoy.AddDays(-40) },
            new Proyecto { Id = 2, Codigo = "PRY-2026-002", Nombre = "Lastreado de camino a finca", ClienteId = 2, Ubicacion = "Sarchí Norte", Inicio = hoy.AddDays(-15) },
            new Proyecto { Id = 3, Codigo = "PRY-2026-003", Nombre = "Drenajes y nivelación de plantación", ClienteId = 3, Ubicacion = "Naranjo centro", Inicio = hoy.AddDays(-70), Estado = EstadoProyecto.Cerrado, CerradoEl = DateTime.Today.AddDays(-10) },
        });

        Asignaciones.AddRange(new[]
        {
            new Asignacion { Id = 1, ProyectoId = 1, EquipoId = 1, OperadorId = 1, Desde = H(lunes, 7), Hasta = H(lunes.AddDays(5), 17) },
            new Asignacion { Id = 2, ProyectoId = 2, EquipoId = 3, OperadorId = 2, Desde = H(lunes, 7), Hasta = H(lunes.AddDays(4), 16) },
            new Asignacion { Id = 3, ProyectoId = 1, EquipoId = 2, OperadorId = 3, Desde = H(lunes.AddDays(1), 8), Hasta = H(lunes.AddDays(1), 12) },
        });

        Reportes.AddRange(new[]
        {
            new ReporteCampo { Id = 1, Talonario = "A", Folio = "0451", Fecha = lunes, ProyectoId = 1, EquipoId = 1, OperadorId = 1, Sitio = "Lote 4", Entrada = H(lunes, 7), Salida = H(lunes, 17), HorometroInicial = 1200, HorometroFinal = 1210, Actividades = "Corte y conformación de terraza", Estado = EstadoReporte.Aprobado, AprobadoPor = "Maikol Alvarado Rojas", AprobadoEl = DateTime.Now.AddDays(-1), RegistradoPor = "Ana Solano Mora" },
            new ReporteCampo { Id = 2, Talonario = "A", Folio = "0452", Fecha = lunes.AddDays(1), ProyectoId = 1, EquipoId = 1, OperadorId = 1, Sitio = "Lote 4", Entrada = H(lunes.AddDays(1), 22), Salida = H(lunes.AddDays(2), 2), HorometroInicial = 1210, HorometroFinal = 1214, Actividades = "Excavación nocturna de zanja", Estado = EstadoReporte.PendienteRevision, RegistradoPor = "Ana Solano Mora" },
            new ReporteCampo { Id = 3, Talonario = "B", Folio = "0120", Fecha = lunes, ProyectoId = 2, EquipoId = 3, OperadorId = 2, Sitio = "Camino a finca", Entrada = H(lunes, 7), Salida = H(lunes, 16), KmInicial = 100, KmFinal = 130, Actividades = "Acarreo de lastre (3 viajes)", Estado = EstadoReporte.Aprobado, AprobadoPor = "Maikol Alvarado Rojas", AprobadoEl = DateTime.Now.AddDays(-1), RegistradoPor = "Ana Solano Mora" },
            new ReporteCampo { Id = 4, Talonario = "A", Folio = "0453", Fecha = lunes.AddDays(1), ProyectoId = 1, EquipoId = 2, OperadorId = 3, Sitio = "Acceso principal", Entrada = H(lunes.AddDays(1), 8), Salida = H(lunes.AddDays(1), 12), Actividades = "Limpieza de cunetas", Estado = EstadoReporte.Devuelto, Observacion = "Revisar hora de salida: el operador indicó 12:30.", RegistradoPor = "Ana Solano Mora" },
        });

        ReglasPago.Add(new ReglaPago { Id = 1, VigenteDesde = new DateOnly(2026, 1, 1), DivisorHoras = 48m, LimiteDiario = 8m, LimiteSemanal = 48m, FactorHoraExtra = 1.5m, PorcentajeCcssObrero = 10.67m, ValidadaPorPropietario = true, Fuente = "Código de Trabajo y tabla CCSS (validar vigencia con contador)" });

        Anticipos.Add(new Anticipo { Id = 1, EmpleadoId = 2, MontoAutorizado = 60000m, Saldo = 40000m, CuotaSemanal = 10000m, Autorizado = hoy.AddDays(-20) });

        Pagos.AddRange(new[]
        {
            new PagoEmpleado { Id = 1, EmpleadoId = 1, SemanaInicio = lunes.AddDays(-7), SalarioBase = 120000m, TarifaOrdinaria = 2500m, HorasExtra = 4, MontoExtra = 15000m, DeduccionCcss = 14404.50m, Estado = EstadoPago.Pagado, AprobadoPor = "Maikol Alvarado Rojas", PagadoEl = DateTime.Today.AddDays(-2), MedioPago = "Transferencia SINPE", Referencia = "SINPE-88412" },
            new PagoEmpleado { Id = 2, EmpleadoId = 2, SemanaInicio = lunes.AddDays(-7), SalarioBase = 105000m, TarifaOrdinaria = 2187.50m, DeduccionCcss = 11203.50m, CuotaAnticipo = 10000m, Estado = EstadoPago.Aprobado, AprobadoPor = "Maikol Alvarado Rojas" },
        });

        Cargos.AddRange(new[]
        {
            new Cargo { Id = 1, ProyectoId = 1, Tipo = TipoCargo.Maquinaria, Fecha = lunes, Descripcion = "EX-01 · folio A-0451", Cantidad = 10, Unidad = "h", PrecioUnitario = 35000m, ReporteId = 1, FacturaId = 1 },
            new Cargo { Id = 2, ProyectoId = 2, Tipo = TipoCargo.Material, Fecha = lunes, Descripcion = "Lastre", Cantidad = 3, Unidad = "m³", PrecioUnitario = 10000m },
            new Cargo { Id = 3, ProyectoId = 2, Tipo = TipoCargo.Envio, Fecha = lunes, Descripcion = "Envío de lastre (10 km facturables)", Cantidad = 10, Unidad = "km", PrecioUnitario = 1000m },
            new Cargo { Id = 4, ProyectoId = 2, Tipo = TipoCargo.Maquinaria, Fecha = lunes, Descripcion = "VG-03 · folio B-0120", Cantidad = 9, Unidad = "h", PrecioUnitario = 18000m, ReporteId = 3 },
            new Cargo { Id = 5, ProyectoId = 3, Tipo = TipoCargo.Maquinaria, Fecha = hoy.AddDays(-30), Descripcion = "NV-04 · folio A-0390", Cantidad = 20, Unidad = "h", PrecioUnitario = 30000m, FacturaId = 2 },
        });

        Tributaria.CodigoActividad = "432101";
        Comprobantes.AddRange(new[]
        {
            new Comprobante { Id = 1, Clave = "50612122600020669005500100001010000000001100000001", Consecutivo = "00100001010000000001", ProyectoId = 1, Emitido = DateTime.Now.AddDays(-1), Subtotal = 350000m, Iva = 45500m, Estado = EstadoComprobante.Aceptado, MensajeHacienda = "Aceptado por el Ministerio de Hacienda.", CargoIds = { 1 }, Entrega = "Enviado a pagos@valleverde.cr" },
            new Comprobante { Id = 2, Clave = "50630112600020669005500100001010000000002100000002", Consecutivo = "00100001010000000002", ProyectoId = 3, Emitido = DateTime.Now.AddDays(-28), Subtotal = 600000m, Iva = 78000m, Estado = EstadoComprobante.Rechazado, MensajeHacienda = "Rechazado: el código de actividad del receptor no coincide con el registro tributario.", CargoIds = { 5 } },
        });

        Creditos.AddRange(new[]
        {
            new Credito { Id = 1, ClienteId = 1, ProyectoId = 1, Origen = "Saldo de factura 00100001010000000001", Monto = 395500m, Autorizado = hoy.AddDays(-1), Vence = hoy.AddDays(29), Abonos = { new Abono { Id = 1, Fecha = hoy, Monto = 100000m, Medio = "SINPE", Constancia = "ABN-0001", RegistradoPor = "Ana Solano Mora" } } },
            new Credito { Id = 2, ClienteId = 3, ProyectoId = 3, Origen = "Cierre de proyecto PRY-2026-003", Monto = 678000m, Autorizado = hoy.AddDays(-45), Vence = hoy.AddDays(-15), Abonos = { new Abono { Id = 2, Fecha = hoy.AddDays(-30), Monto = 300000m, Medio = "Transferencia", Constancia = "ABN-0002", RegistradoPor = "Maikol Alvarado Rojas" } } },
        });

        Obligaciones.AddRange(new[]
        {
            new Obligacion { Id = 1, ProveedorId = 4, NumeroFactura = "FG-10021", Tipo = TipoObligacion.Combustible, Vehiculo = "VG-03", Fecha = hoy.AddDays(-10), Vence = hoy.AddDays(3), Monto = 185000m },
            new Obligacion { Id = 2, ProveedorId = 4, NumeroFactura = "FG-10022", Tipo = TipoObligacion.Combustible, Vehiculo = "EX-01", Fecha = hoy.AddDays(-8), Vence = hoy.AddDays(-1), Monto = 240000m },
            new Obligacion { Id = 3, ProveedorId = 5, NumeroFactura = "LV-5531", Tipo = TipoObligacion.Aceites, Vehiculo = "BH-02", Fecha = hoy.AddDays(-5), Vence = hoy.AddDays(10), Monto = 62000m },
            new Obligacion { Id = 4, ProveedorId = 4, NumeroFactura = "FG-09980", Tipo = TipoObligacion.Combustible, Vehiculo = "NV-04", Fecha = hoy.AddDays(-30), Vence = hoy.AddDays(-15), Monto = 150000m, Pagada = true, PagadaEl = hoy.AddDays(-16), Respaldo = "Transferencia BNCR-7781" },
        });

        Avisos.AddRange(new[]
        {
            new Aviso { Id = 1, ObligacionId = 1, Fecha = hoy, Franja = "06:30", Estado = EstadoAviso.Entregado, IdExterno = "wamid.HBgM001", Detalle = "Entregado al dispositivo (no confirma lectura)", Intentos = 1 },
            new Aviso { Id = 2, ObligacionId = 1, Fecha = hoy, Franja = "12:00", Estado = EstadoAviso.Programado, Intentos = 0 },
            new Aviso { Id = 3, ObligacionId = 2, Fecha = hoy, Franja = "06:30", Estado = EstadoAviso.Fallido, Detalle = "Servicio de WhatsApp no disponible (HTTP 503). Aviso interno disponible.", Intentos = 1 },
            new Aviso { Id = 4, ObligacionId = 2, Fecha = hoy, Franja = "12:00", Estado = EstadoAviso.Programado, Intentos = 0 },
            new Aviso { Id = 5, ObligacionId = 4, Fecha = hoy.AddDays(-15), Franja = "12:00", Estado = EstadoAviso.Cancelado, Detalle = "Obligación pagada antes del envío", Intentos = 0 },
        });

        Publicaciones.AddRange(new[]
        {
            new Publicacion { Id = 1, Categoria = "Servicio", Titulo = "Movimiento de tierra", Descripcion = "Cortes, rellenos y conformación de terrazas para construcción y proyectos agrícolas.", Icono = "excavadora", ModificadoPor = "Maikol Alvarado Rojas", Modificado = DateTime.Now.AddDays(-20) },
            new Publicacion { Id = 2, Categoria = "Servicio", Titulo = "Alquiler de maquinaria con operador", Descripcion = "Excavadora, back hoe, niveladora y vagonetas por hora, con operadores con experiencia.", Icono = "maquina", ModificadoPor = "Maikol Alvarado Rojas", Modificado = DateTime.Now.AddDays(-20) },
            new Publicacion { Id = 3, Categoria = "Servicio", Titulo = "Caminos y lastreado", Descripcion = "Apertura, nivelación y lastreado de caminos de finca y accesos.", Icono = "camino", ModificadoPor = "Ana Solano Mora", Modificado = DateTime.Now.AddDays(-5) },
            new Publicacion { Id = 4, Categoria = "Producto", Titulo = "Venta de materiales", Descripcion = "Lastre, arena, piedra y tierra negra con entrega en vagoneta.", Icono = "material", ModificadoPor = "Maikol Alvarado Rojas", Modificado = DateTime.Now.AddDays(-20) },
            new Publicacion { Id = 5, Categoria = "Servicio", Titulo = "Demoliciones (temporada 2025)", Descripcion = "Publicación retirada.", Icono = "maquina", Publicada = false, ModificadoPor = "Maikol Alvarado Rojas", Modificado = DateTime.Now.AddDays(-60) },
        });

        Respaldos.AddRange(new[]
        {
            new Respaldo { Id = 1, Fecha = DateTime.Today.AddDays(-2).AddHours(2), Exitoso = true, Ubicacion = "almacen-externo://respaldos/diario/2", Detalle = "Copia cifrada completada (412 MB)" },
            new Respaldo { Id = 2, Fecha = DateTime.Today.AddDays(-1).AddHours(2), Exitoso = false, Ubicacion = "almacen-externo://respaldos/diario/1", Detalle = "Fallo: tiempo de espera agotado al subir la copia" },
            new Respaldo { Id = 3, Fecha = DateTime.Today.AddHours(2), Exitoso = true, Ubicacion = "almacen-externo://respaldos/diario/0", Detalle = "Copia cifrada completada (415 MB)" },
            new Respaldo { Id = 4, Fecha = DateTime.Today.AddDays(-9).AddHours(10), Tipo = "Restauración de prueba", Exitoso = true, Ubicacion = "entorno-aislado", Detalle = "Integridad verificada: 46 tablas, conteos coinciden. Producción no fue reemplazada." },
        });

        Auditar("Maikol Alvarado Rojas", "Reporte", "Aprobación de horas", "A-0451");
        Auditar("Ana Solano Mora", "Reporte", "Corrección de reporte", "A-0453", "Reporte devuelto con observación sobre la hora de salida");
        Auditar("Maikol Alvarado Rojas", "Comprobante", "Emisión de factura", "00100001010000000001");
        Auditar("Ana Solano Mora", "Abono", "Registro de abono", "ABN-0001", "₡100 000 al crédito #1");
    }
}
