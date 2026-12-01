namespace StockVentas.Core.Modelos;

public enum MedioPago
{
    Efectivo,
    /// <summary>Tarjeta de crédito (puede tener recargo).</summary>
    Tarjeta,
    Transferencia,
    CuentaCorriente,
    /// <summary>Tarjeta de débito (sin recargo).</summary>
    Debito,
    /// <summary>Pago con QR (puede tener recargo).</summary>
    QR
}

/// <summary>
/// Cómo se vende un producto. Por unidad, la cantidad es un número entero. Por kg, el precio es por kilo,
/// el stock se cuenta en kg y en la venta la cantidad se escribe en gramos.
/// </summary>
public enum UnidadMedida
{
    Unidad,
    Kg
}

public enum MotivoCancelacion
{
    /// <summary>El stock vuelve a sumarse y el monto se resta de la caja.</summary>
    Devolucion,
    /// <summary>El stock no vuelve, el monto se resta de la caja y el producto va a la lista de fallidos.</summary>
    Fallido,
    /// <summary>El stock no vuelve, el monto se resta de la caja y el costo se resta de las ganancias.</summary>
    Vencido
}

public enum TipoMovimiento
{
    /// <summary>Venta pagada con cuenta corriente (suma deuda).</summary>
    CompraVenta,
    /// <summary>Pago del cliente (resta deuda).</summary>
    Pago,
    /// <summary>Compra cargada a mano por el administrador (suma deuda).</summary>
    CompraManual,
    /// <summary>Reversión de una compra por cancelación de la venta (resta deuda).</summary>
    AnulacionCompra
}
