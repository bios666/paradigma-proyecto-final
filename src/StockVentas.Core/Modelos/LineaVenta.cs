namespace StockVentas.Core.Modelos;

/// <summary>
/// COMPOSICIÓN: solo la crea la Venta y no existe fuera de ella.
/// ASOCIACIÓN: se relaciona con el Producto vendido por su código.
/// </summary>
public class LineaVenta
{
    [JsonInclude] public long CodigoProducto { get; private set; }
    [JsonInclude] public string Descripcion { get; private set; } = string.Empty;

    [JsonInclude] public decimal Cantidad { get; private set; }

    [JsonInclude] public UnidadMedida UnidadMedida { get; private set; } = UnidadMedida.Unidad;

    [JsonInclude] public decimal PrecioUnitario { get; private set; }
    [JsonInclude] public decimal CostoUnitario { get; private set; }

    [JsonInclude] public decimal PorcentajePromocion { get; private set; }

    [JsonConstructor]
    private LineaVenta() { }

    internal LineaVenta(Producto producto, decimal cantidad)
    {
        CodigoProducto = producto.Codigo;
        Descripcion = producto.Descripcion;
        Cantidad = cantidad;
        UnidadMedida = producto.UnidadMedida;
        PrecioUnitario = producto.PrecioConPromocion;
        CostoUnitario = producto.PrecioCosto;
        PorcentajePromocion = producto.PorcentajePromocion;
    }

    public decimal Subtotal => Cantidad * PrecioUnitario;
    public decimal CostoTotal => Cantidad * CostoUnitario;

    public string CantidadTexto => Formato.CantidadVendida(Cantidad, UnidadMedida);

    public string PrecioUnitarioTexto => Formato.Precio(PrecioUnitario, UnidadMedida);

    internal void Sumar(decimal cantidad) => Cantidad += cantidad;
}
