namespace StockVentas.Core.Utilidades;

/// <summary>Valores fijos del sistema (ver hoja «Parámetros» de la planilla de reglas).</summary>
public static class ReglasSistema
{
    public const int LargoMinimoContrasena = 6;
    public const int IntentosMaximos = 5;
    public const int UmbralPocoStockInicial = 5;
    /// <summary>Con cuántos días de anticipación se avisa que un producto va a vencer, si no se indica otro.</summary>
    public const int DiasAvisoVencimientoInicial = 7;
    public const int CantidadCodigosRespaldo = 2;
    public const int CopiasConservadas = 30;
    public const int DniMinimo = 1_000_000;
    public const int DniMaximo = 99_999_999;

    public static readonly TimeSpan EsperaTrasBloqueo = TimeSpan.FromMinutes(1);

    /// <summary>Categorías que se ofrecen al cargar un producto (en este orden).</summary>
    public static readonly IReadOnlyList<string> CategoriasPredeterminadas = new[]
    {
        "Embutidos", "Panificados", "Higiene", "Almacén", "Bebidas",
        "Golosinas", "Cigarrillos", "Cotillón", "Librería", "Bazar"
    };
}
