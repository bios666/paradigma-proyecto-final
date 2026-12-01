namespace StockVentas.Escritorio.Soporte;

/// <summary>Lee un período escrito a mano («desde» y «hasta», día/mes/año). «Hasta» incluye todo ese día.</summary>
public static class Periodo
{
    /// <summary>Devuelve null si está bien, o el mensaje de error para mostrar.</summary>
    public static string? Leer(string desdeTexto, string hastaTexto, out DateTime? desde, out DateTime? hasta)
    {
        desde = hasta = null;
        if (!string.IsNullOrWhiteSpace(desdeTexto))
        {
            if (!Entradas.TryFecha(desdeTexto, out var d))
                return "Escribí la fecha «Desde» como día/mes/año (por ejemplo 01/11/2026), o dejala vacía.";
            desde = d;
        }
        if (!string.IsNullOrWhiteSpace(hastaTexto))
        {
            if (!Entradas.TryFecha(hastaTexto, out var h))
                return "Escribí la fecha «Hasta» como día/mes/año (por ejemplo 30/11/2026), o dejala vacía.";
            hasta = h.AddDays(1).AddTicks(-1); // todo el día
        }
        if (desde > hasta)
            return "La fecha «Desde» es posterior a «Hasta».";
        return null;
    }

    public static (string Desde, string Hasta) Hoy(DateTime ahora) => (Formato.Dia(ahora), Formato.Dia(ahora));

    public static (string Desde, string Hasta) EsteMes(DateTime ahora) =>
        (Formato.Dia(new DateTime(ahora.Year, ahora.Month, 1)), Formato.Dia(ahora));

    public static (string Desde, string Hasta) MesAnterior(DateTime ahora)
    {
        var inicio = new DateTime(ahora.Year, ahora.Month, 1).AddMonths(-1);
        return (Formato.Dia(inicio), Formato.Dia(inicio.AddMonths(1).AddDays(-1)));
    }
}
