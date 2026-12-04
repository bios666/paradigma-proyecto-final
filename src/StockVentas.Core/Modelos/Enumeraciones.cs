namespace StockVentas.Core.Modelos;

public enum MedioPago
{
    Efectivo,
    Tarjeta,
    Transferencia,
    CuentaCorriente,
    Debito,
    QR
}

public enum UnidadMedida
{
    Unidad,
    Kg
}

public enum MotivoCancelacion
{
    Devolucion,
    Fallido,
    Vencido
}

public enum TipoMovimiento
{
    CompraVenta,
    Pago,
    CompraManual,
    AnulacionCompra
}
