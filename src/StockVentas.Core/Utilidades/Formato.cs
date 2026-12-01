using System.Globalization;

namespace StockVentas.Core.Utilidades;

public static class Formato
{
    // Formato argentino fijo (1.234,50), independiente de la configuración del sistema operativo.
    private static readonly NumberFormatInfo NumeroAr = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberDecimalDigits = 2
    };

    public static string Moneda(decimal monto) => "$ " + monto.ToString("N2", NumeroAr);

    public static string Fecha(DateTime fecha) =>
        fecha.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Número para volver a editarlo en un cuadro de texto (1500,5), sin el signo $ ni puntos de miles.</summary>
    public static string NumeroEditable(decimal numero) => numero.ToString("0.##", NumeroAr);

    /// <summary>Cantidad con puntos de miles y hasta 3 decimales (1.250 o 12,5).</summary>
    public static string Numero(decimal numero) => numero.ToString("#,0.###", NumeroAr);

    /// <summary>Cantidad para volver a editarla (12,5), sin puntos de miles.</summary>
    public static string CantidadEditable(decimal cantidad) => cantidad.ToString("0.###", NumeroAr);

    /// <summary>Porcentaje sin decimales de más (10% o 12,5%).</summary>
    public static string Porcentaje(decimal porcentaje) => NumeroEditable(porcentaje) + "%";

    /// <summary>Stock con su unidad: «1 unidad», «3 unidades» o «12,5 kg».</summary>
    public static string Stock(decimal cantidad, UnidadMedida unidad) =>
        unidad == UnidadMedida.Kg ? $"{Numero(cantidad)} kg"
        : cantidad == 1 ? "1 unidad" : $"{Numero(cantidad)} unidades";

    /// <summary>
    /// Cantidad de una venta como la escribe el cajero: «3 u» por unidad o «250 gr» por peso
    /// (los productos por kg guardan la cantidad en kg y se venden en gramos).
    /// </summary>
    public static string CantidadVendida(decimal cantidad, UnidadMedida unidad) =>
        unidad == UnidadMedida.Kg ? $"{Numero(cantidad * 1000m)} gr" : $"{Numero(cantidad)} u";

    /// <summary>Cantidad corta para listas: «3» por unidad o «250 gr» por peso.</summary>
    public static string CantidadCorta(decimal cantidad, UnidadMedida unidad) =>
        unidad == UnidadMedida.Kg ? CantidadVendida(cantidad, unidad) : Numero(cantidad);

    /// <summary>Suma cantidades sin mezclar unidades: «3 unidades», «1,5 kg» o «3 unidades y 1,5 kg».</summary>
    public static string TotalCantidades(IEnumerable<(decimal Cantidad, UnidadMedida Unidad)> cantidades)
    {
        var lista = cantidades.ToList();
        var unidades = lista.Where(c => c.Unidad == UnidadMedida.Unidad).Sum(c => c.Cantidad);
        var kilos = lista.Where(c => c.Unidad == UnidadMedida.Kg).Sum(c => c.Cantidad);
        if (kilos == 0) return Stock(unidades, UnidadMedida.Unidad);
        if (unidades == 0) return Stock(kilos, UnidadMedida.Kg);
        return $"{Stock(unidades, UnidadMedida.Unidad)} y {Stock(kilos, UnidadMedida.Kg)}";
    }

    /// <summary>Precio con su referencia: «$ 1.950,00» por unidad o «$ 1.950,00 / kg» por peso.</summary>
    public static string Precio(decimal precio, UnidadMedida unidad) =>
        unidad == UnidadMedida.Kg ? $"{Moneda(precio)} / kg" : Moneda(precio);

    public static string Nombre(UnidadMedida unidad) => unidad == UnidadMedida.Kg ? "Kg" : "Unidad";

    /// <summary>Solo la fecha, sin la hora (por ejemplo 31/12/2026).</summary>
    public static string Dia(DateTime fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Nombre(MedioPago medio) => medio switch
    {
        MedioPago.Efectivo => "Efectivo",
        MedioPago.Tarjeta => "Tarjeta de crédito",
        MedioPago.Debito => "Débito",
        MedioPago.QR => "QR",
        MedioPago.Transferencia => "Transferencia",
        MedioPago.CuentaCorriente => "Cuenta corriente",
        _ => medio.ToString()
    };

    public static string Nombre(MotivoCancelacion motivo) => motivo switch
    {
        MotivoCancelacion.Devolucion => "Devolución",
        MotivoCancelacion.Fallido => "Fallido",
        MotivoCancelacion.Vencido => "Vencido",
        _ => motivo.ToString()
    };
}
