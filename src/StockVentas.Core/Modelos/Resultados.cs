namespace StockVentas.Core.Modelos;

// Datos que viajan como argumentos o respuestas de los mensajes. Son registros simples (record):
// solo agrupan valores, no tienen comportamiento propio.

/// <summary>Credenciales recién generadas del administrador (se guardan en un único archivo credenciales.txt).</summary>
public sealed record CredencialesGeneradas(string Contrasena, IReadOnlyList<string> CodigosRespaldo);

public sealed record DatosEmpleado(string Nombre, string Apellido, int Dni, string Usuario, string Contrasena);

/// <summary>Cambios de un empleado. El DNI no cambia (es su identidad). La contraseña nueva es opcional.</summary>
public sealed record CambiosEmpleado(
    string Nombre, string Apellido, string Usuario, decimal HorasTrabajadas, decimal Sueldo, string? ContrasenaNueva = null);

public sealed record DatosProducto(
    string Descripcion,
    string Categoria,
    string Proveedor,
    decimal PrecioCosto,
    decimal MargenGanancia,
    string? CodigoBarras = null,
    int UmbralPocoStock = ReglasSistema.UmbralPocoStockInicial,
    decimal CantidadInicial = 0,
    string Marca = "",
    DateTime? FechaVencimiento = null,
    int DiasAvisoVencimiento = ReglasSistema.DiasAvisoVencimientoInicial,
    UnidadMedida UnidadMedida = UnidadMedida.Unidad);

/// <summary>Montos de una caja, con las cancelaciones ya descontadas.</summary>
public sealed record SaldoCaja(
    decimal MontoInicial,
    decimal VentasEfectivo,
    decimal VentasTarjeta,
    decimal VentasTransferencia,
    decimal VentasCuentaCorriente,
    decimal PagosDeuda,
    decimal VentasDebito = 0,
    decimal VentasQR = 0,
    decimal SalidasDinero = 0)
{
    public static readonly SaldoCaja Cero = new(0, 0, 0, 0, 0, 0);

    /// <summary>Efectivo que debería haber: inicial + ventas en efectivo + pagos de deuda − salidas de dinero.</summary>
    public decimal SaldoEfectivo => MontoInicial + VentasEfectivo + PagosDeuda - SalidasDinero;

    /// <summary>Total vendido con todos los medios de pago.</summary>
    public decimal TotalVendido =>
        VentasEfectivo + VentasDebito + VentasTarjeta + VentasTransferencia + VentasQR + VentasCuentaCorriente;

    public static SaldoCaja operator +(SaldoCaja a, SaldoCaja b) => new(
        a.MontoInicial + b.MontoInicial,
        a.VentasEfectivo + b.VentasEfectivo,
        a.VentasTarjeta + b.VentasTarjeta,
        a.VentasTransferencia + b.VentasTransferencia,
        a.VentasCuentaCorriente + b.VentasCuentaCorriente,
        a.PagosDeuda + b.PagosDeuda,
        a.VentasDebito + b.VentasDebito,
        a.VentasQR + b.VentasQR,
        a.SalidasDinero + b.SalidasDinero);
}

public sealed record ResumenPago(decimal Subtotal, decimal PorcentajeRecargo, decimal Recargo, decimal Total);
public sealed record ResultadoCancelacion(Venta Venta, string? Aviso);

public sealed record FiltroVentas(
    DateTime? Desde = null,
    DateTime? Hasta = null,
    int? DniEmpleado = null,
    int? DniCliente = null,
    bool? Canceladas = null,
    MotivoCancelacion? Motivo = null);

public sealed record ResultadoHistorial(IReadOnlyList<Venta> Ventas, decimal TotalVigente);

public sealed record ProductoFallido(
    DateTime Fecha, long CodigoProducto, string Descripcion, decimal Cantidad, decimal CostoUnitario, int NumeroVenta,
    UnidadMedida UnidadMedida = UnidadMedida.Unidad);

/// <summary>Cuánto se vendió de un producto en un período (sin el recargo de tarjeta). Por kg, las «unidades» son kg.</summary>
public sealed record ProductoVendido(long Codigo, string Descripcion, decimal Unidades, decimal Importe,
    UnidadMedida UnidadMedida = UnidadMedida.Unidad);

public sealed record ReporteGanancias(decimal Ventas, decimal CostoVentas, decimal CostoVencidos, decimal Ganancia);
