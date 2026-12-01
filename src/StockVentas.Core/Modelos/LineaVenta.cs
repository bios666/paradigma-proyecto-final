namespace StockVentas.Core.Modelos;

/// <summary>
/// Un producto dentro de una venta, con la cantidad y el precio del momento (la clase que se agregó
/// al diagrama). COMPOSICIÓN: solo la crea la Venta y no existe fuera de ella.
/// Guarda una copia de la descripción, la unidad de medida y los precios: si después cambia el producto,
/// las ventas anteriores no cambian.
/// </summary>
public class LineaVenta
{
    [JsonInclude] public long CodigoProducto { get; private set; }
    [JsonInclude] public string Descripcion { get; private set; } = string.Empty;

    /// <summary>Unidades o kg, según la unidad de medida (250 gr se guardan como 0,25 kg).</summary>
    [JsonInclude] public decimal Cantidad { get; private set; }

    /// <summary>Por unidad o por kg (las ventas guardadas antes de que existiera quedan «por unidad»).</summary>
    [JsonInclude] public UnidadMedida UnidadMedida { get; private set; } = UnidadMedida.Unidad;

    /// <summary>Precio de una unidad o de un kg, con la promoción ya descontada.</summary>
    [JsonInclude] public decimal PrecioUnitario { get; private set; }
    [JsonInclude] public decimal CostoUnitario { get; private set; }

    /// <summary>Descuento de la promoción que tenía el producto al venderlo (0 = sin promoción).</summary>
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

    /// <summary>
    /// Precio por cantidad: unidades × precio, o kg × precio por kg (que es lo mismo que gramos × precio por gramo).
    /// No se redondea acá: se redondea el total de la venta y al mostrarlo.
    /// </summary>
    public decimal Subtotal => Cantidad * PrecioUnitario;
    public decimal CostoTotal => Cantidad * CostoUnitario;

    /// <summary>«3 u» o «250 gr».</summary>
    public string CantidadTexto => Formato.CantidadVendida(Cantidad, UnidadMedida);

    /// <summary>«$ 1.500,00» o «$ 1.950,00 / kg».</summary>
    public string PrecioUnitarioTexto => Formato.Precio(PrecioUnitario, UnidadMedida);

    internal void Sumar(decimal cantidad) => Cantidad += cantidad;
}
