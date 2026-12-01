namespace StockVentas.Core.Utilidades;

public static class Calculo
{
    public static decimal Redondear(decimal valor) =>
        Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>precioFinal = costo × (1 + margen/100), redondeado a 2 decimales.</summary>
    public static decimal PrecioFinal(decimal costo, decimal margenPorcentaje) =>
        Redondear(costo * (1m + margenPorcentaje / 100m));

    /// <summary>
    /// Precio por gramo de un producto que se vende por kg: precio por kg / 1000.
    /// No se redondea: se redondea recién al mostrarlo.
    /// </summary>
    public static decimal PrecioPorGramo(decimal precioPorKg) => precioPorKg / 1000m;

    /// <summary>Precio con una promoción (descuento en %), redondeado a centavos porque es un precio de venta.</summary>
    public static decimal ConDescuento(decimal precio, decimal porcentaje) =>
        porcentaje == 0 ? precio : Redondear(precio * (1m - porcentaje / 100m));

    /// <summary>Precio ajustado en un porcentaje (positivo sube, negativo baja), redondeado a centavos.</summary>
    public static decimal Ajustar(decimal precio, decimal porcentaje) => Redondear(precio * (1m + porcentaje / 100m));

    /// <summary>
    /// Lo inverso: qué margen (%) da ese precio final. Se guarda con 10 decimales para que, al volver a
    /// calcular el precio final, dé exactamente el precio que se escribió (por ejemplo 1100 → 1500 = 36,36…%).
    /// </summary>
    public static decimal MargenPara(decimal costo, decimal precioFinal)
    {
        if (costo <= 0) throw new ReglaNegocioException("El precio de costo tiene que ser mayor a 0.");
        return Math.Round((precioFinal / costo - 1m) * 100m, 10, MidpointRounding.AwayFromZero);
    }
}
