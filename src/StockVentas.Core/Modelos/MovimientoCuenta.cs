namespace StockVentas.Core.Modelos;

/// <summary>
/// Un renglón de la cuenta corriente de un cliente. Es PARTE del Cliente (composición): lo crea el
/// propio Cliente y no existe fuera de él. El monto siempre es positivo; el tipo dice si suma o resta deuda.
/// </summary>
public class MovimientoCuenta
{
    [JsonInclude] public int Id { get; private set; }
    [JsonInclude] public DateTime Fecha { get; private set; }
    [JsonInclude] public TipoMovimiento Tipo { get; private set; }
    [JsonInclude] public decimal Monto { get; private set; }
    [JsonInclude] public string Descripcion { get; private set; } = string.Empty;
    [JsonInclude] public int DniEmpleado { get; private set; }
    [JsonInclude] public int? NumeroVenta { get; private set; }
    [JsonInclude] public int? NumeroCaja { get; private set; }
    [JsonInclude] public bool Anulado { get; private set; }
    [JsonInclude] public string? MotivoAnulacion { get; private set; }

    [JsonConstructor]
    private MovimientoCuenta() { }

    internal MovimientoCuenta(int id, DateTime fecha, TipoMovimiento tipo, decimal monto, string descripcion,
        int dniEmpleado, int? numeroVenta = null, int? numeroCaja = null)
    {
        Id = id;
        Fecha = fecha;
        Tipo = tipo;
        Monto = monto;
        Descripcion = descripcion;
        DniEmpleado = dniEmpleado;
        NumeroVenta = numeroVenta;
        NumeroCaja = numeroCaja;
    }

    public bool SumaDeuda => Tipo is TipoMovimiento.CompraVenta or TipoMovimiento.CompraManual;

    internal void Corregir(decimal monto, string descripcion)
    {
        Monto = monto;
        Descripcion = descripcion;
    }

    internal void Anular(string motivo)
    {
        Anulado = true;
        MotivoAnulacion = motivo;
    }
}
