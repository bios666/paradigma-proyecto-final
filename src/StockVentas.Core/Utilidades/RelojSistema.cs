namespace StockVentas.Core.Utilidades;

public sealed class RelojSistema : IReloj
{
    public DateTime Ahora => DateTime.Now;
}
