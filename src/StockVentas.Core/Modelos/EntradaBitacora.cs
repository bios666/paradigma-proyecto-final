namespace StockVentas.Core.Modelos;

/// <summary>Registro de una operación sensible. Una vez creado no se modifica (solo lectura).</summary>
public class EntradaBitacora
{
    [JsonInclude] public DateTime Fecha { get; private set; }
    [JsonInclude] public int DniUsuario { get; private set; }
    [JsonInclude] public string Usuario { get; private set; } = string.Empty;
    [JsonInclude] public string Accion { get; private set; } = string.Empty;
    [JsonInclude] public string Detalle { get; private set; } = string.Empty;

    [JsonConstructor]
    private EntradaBitacora() { }

    internal EntradaBitacora(DateTime fecha, Empleado? usuario, string accion, string detalle)
    {
        Fecha = fecha;
        DniUsuario = usuario?.Dni ?? 0;
        Usuario = usuario?.NombreCompleto ?? "Sistema";
        Accion = accion;
        Detalle = detalle;
    }
}
