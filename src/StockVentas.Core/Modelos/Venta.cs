using System.Text;

namespace StockVentas.Core.Modelos;

/// <summary>
/// Venta. Mientras no está confirmada funciona como carrito.
/// COMPOSICIÓN: la venta crea sus <see cref="LineaVenta"/> por dentro y solo deja leerlas.
/// Los métodos AnadirProducto, EliminarProducto y AnadirCantidad son los del diagrama.
/// ASOCIACIÓN: la venta «conoce» a su empleado, su caja y su cliente por el número o el DNI.
/// </summary>
public class Venta : IMostrable
{
    private const int AnchoTicket = 40;

    [JsonInclude] public int NumeroVenta { get; private set; }
    [JsonInclude] public DateTime FechaVenta { get; private set; }
    [JsonInclude] public MedioPago MedioPago { get; private set; } = MedioPago.Efectivo;
    [JsonInclude] public int DniEmpleado { get; private set; }
    [JsonInclude] public int NumeroCaja { get; private set; }
    [JsonInclude] public int? DniCliente { get; private set; }
    [JsonInclude] public decimal PorcentajeRecargo { get; private set; }
    [JsonInclude] public decimal Recargo { get; private set; }
    [JsonInclude] public decimal? MontoRecibido { get; private set; }
    [JsonInclude] public CancelacionVenta? Cancelacion { get; private set; }

    [JsonInclude, JsonPropertyName("Productos")]
    private List<LineaVenta> _productos = new();

    [JsonConstructor]
    private Venta() { }

    /// <summary>Carrito nuevo de un empleado en su caja (lo crea el Comercio).</summary>
    internal Venta(int dniEmpleado, int numeroCaja)
    {
        DniEmpleado = dniEmpleado;
        NumeroCaja = numeroCaja;
    }

    // ---- Consultas ----

    /// <summary>«productos» del diagrama: ahora son líneas con cantidad y precio del momento.</summary>
    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<LineaVenta> Productos => _productos;

    public bool EstaConfirmada => NumeroVenta > 0;
    public bool EstaCancelada => Cancelacion != null;

    /// <summary>
    /// ¿Lleva comprobante de pago? Las ventas en cuenta corriente no: el cliente no pagó, solo sumó deuda.
    /// </summary>
    public bool TieneComprobante => MedioPago != MedioPago.CuentaCorriente;
    public decimal Subtotal => Calculo.Redondear(_productos.Sum(l => l.Subtotal));
    public decimal Total => Subtotal + Recargo;
    public decimal? Vuelto => MontoRecibido is { } recibido ? recibido - Total : null;
    public decimal CostoTotal => _productos.Sum(l => l.CostoTotal);

    public decimal CantidadDe(long codigoProducto) =>
        _productos.FirstOrDefault(l => l.CodigoProducto == codigoProducto)?.Cantidad ?? 0;

    // ---- Métodos del diagrama (carrito) ----

    /// <summary>
    /// anadirProducto(): si el producto ya está en la venta, suma la cantidad. La cantidad va en la unidad del
    /// producto: unidades, o kg para los que se venden por peso (250 gr = 0,25).
    /// </summary>
    public void AnadirProducto(Producto producto, decimal cantidad)
    {
        ExigirNoConfirmada();
        var linea = _productos.FirstOrDefault(l => l.CodigoProducto == producto.Codigo);
        producto.ValidarDisponible(cantidad, linea?.Cantidad ?? 0);

        if (linea == null) _productos.Add(new LineaVenta(producto, cantidad));
        else linea.Sumar(cantidad);
    }

    /// <summary>SOBRECARGA (polimorfismo estático): mismo nombre, otros parámetros. Agrega una unidad.</summary>
    public void AnadirProducto(Producto producto) => AnadirProducto(producto, 1);

    /// <summary>anadirCantidad(): suma cantidad a un producto que ya está en la venta.</summary>
    public void AnadirCantidad(Producto producto, decimal cantidad)
    {
        ExigirNoConfirmada();
        var linea = _productos.FirstOrDefault(l => l.CodigoProducto == producto.Codigo)
            ?? throw new ReglaNegocioException("Ese producto todavía no está en la venta.");
        producto.ValidarDisponible(cantidad, linea.Cantidad);
        linea.Sumar(cantidad);
    }

    /// <summary>eliminarProducto() del diagrama (eliminarDelCarrito en Caja).</summary>
    public void EliminarProducto(long codigoProducto)
    {
        ExigirNoConfirmada();
        var linea = _productos.FirstOrDefault(l => l.CodigoProducto == codigoProducto)
            ?? throw new ReglaNegocioException("Ese producto no está en la venta.");
        _productos.Remove(linea);
    }

    public string MostrarInfo() =>
        $"Venta N° {NumeroVenta} - {Formato.Fecha(FechaVenta)} - {Formato.Nombre(MedioPago)} - {Formato.Moneda(Total)}" +
        (EstaCancelada ? $" (cancelada: {Formato.Nombre(Cancelacion!.Motivo)})" : "");

    // ---- Cambios de estado (los pide el Comercio después de validar) ----

    internal void Confirmar(int numero, DateTime fecha, MedioPago medioPago, int? dniCliente, ResumenPago resumen, decimal? montoRecibido)
    {
        ExigirNoConfirmada();
        NumeroVenta = numero;
        FechaVenta = fecha;
        MedioPago = medioPago;
        DniCliente = dniCliente;
        PorcentajeRecargo = resumen.PorcentajeRecargo;
        Recargo = resumen.Recargo;
        MontoRecibido = montoRecibido;
    }

    internal void Cancelar(DateTime fecha, MotivoCancelacion motivo, string? nota, int dniEmpleado)
    {
        if (EstaCancelada) throw new ReglaNegocioException("Esa venta ya está cancelada.");
        Cancelacion = new CancelacionVenta(fecha, motivo, nota, dniEmpleado);
    }

    private void ExigirNoConfirmada()
    {
        if (EstaConfirmada)
            throw new ReglaNegocioException("Esta venta ya fue confirmada y no se puede modificar.");
    }

    // ---- ticketVenta() del diagrama ----

    /// <summary>Texto del ticket. La pantalla lo muestra o lo guarda como archivo.</summary>
    public string GenerarTicket()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Centrar("COMPROBANTE DE VENTA"));
        if (EstaCancelada) sb.AppendLine(Centrar("*** CANCELADA ***"));
        sb.AppendLine(new string('=', AnchoTicket));
        sb.AppendLine($"Venta N° {NumeroVenta:D6}");
        sb.AppendLine($"Fecha: {Formato.Fecha(FechaVenta)}");
        sb.AppendLine(new string('-', AnchoTicket));

        foreach (var linea in _productos)
        {
            var cantidad = linea.UnidadMedida == UnidadMedida.Kg ? linea.CantidadTexto : Formato.Numero(linea.Cantidad);
            sb.AppendLine(DosColumnas($"{cantidad} x {linea.Descripcion}", Formato.Moneda(linea.Subtotal)));
            if (linea.UnidadMedida == UnidadMedida.Kg)
                sb.AppendLine($"    {linea.PrecioUnitarioTexto}");
            else if (linea.Cantidad > 1)
                sb.AppendLine($"    {Formato.Moneda(linea.PrecioUnitario)} c/u");
            if (linea.PorcentajePromocion > 0)
                sb.AppendLine($"    Promoción -{Formato.Porcentaje(linea.PorcentajePromocion)} incluida");
        }

        sb.AppendLine(new string('-', AnchoTicket));
        if (Recargo > 0)
        {
            sb.AppendLine(DosColumnas("Subtotal", Formato.Moneda(Subtotal)));
            var medio = MedioPago == MedioPago.Tarjeta ? "crédito" : Formato.Nombre(MedioPago);
            sb.AppendLine(DosColumnas($"Recargo {medio} ({PorcentajeRecargo:0.##}%)", Formato.Moneda(Recargo)));
        }
        sb.AppendLine(DosColumnas("TOTAL", Formato.Moneda(Total)));
        sb.AppendLine(DosColumnas("Medio de pago", Formato.Nombre(MedioPago)));
        if (MedioPago == MedioPago.Efectivo && MontoRecibido is { } recibido)
        {
            sb.AppendLine(DosColumnas("Recibido", Formato.Moneda(recibido)));
            sb.AppendLine(DosColumnas("Vuelto", Formato.Moneda(recibido - Total)));
        }

        if (Cancelacion is { } cancelacion)
        {
            sb.AppendLine(new string('-', AnchoTicket));
            sb.AppendLine($"Cancelada el {Formato.Fecha(cancelacion.Fecha)}");
            sb.AppendLine($"Motivo: {Formato.Nombre(cancelacion.Motivo)}");
            if (!string.IsNullOrWhiteSpace(cancelacion.Nota)) sb.AppendLine($"Nota: {cancelacion.Nota}");
        }

        sb.AppendLine(new string('=', AnchoTicket));
        sb.AppendLine(Centrar("¡Gracias por su compra!"));
        return sb.ToString();
    }

    private static string Centrar(string texto) =>
        texto.Length >= AnchoTicket ? texto : new string(' ', (AnchoTicket - texto.Length) / 2) + texto;

    private static string DosColumnas(string izquierda, string derecha)
    {
        var maxIzquierda = AnchoTicket - derecha.Length - 1;
        if (izquierda.Length > maxIzquierda) izquierda = izquierda[..Math.Max(0, maxIzquierda)];
        return izquierda + new string(' ', AnchoTicket - izquierda.Length - derecha.Length) + derecha;
    }
}

/// <summary>Datos de la cancelación de una venta (parte de la Venta).</summary>
public class CancelacionVenta
{
    [JsonInclude] public DateTime Fecha { get; private set; }
    [JsonInclude] public MotivoCancelacion Motivo { get; private set; }
    [JsonInclude] public string? Nota { get; private set; }
    [JsonInclude] public int DniEmpleado { get; private set; }

    [JsonConstructor]
    private CancelacionVenta() { }

    internal CancelacionVenta(DateTime fecha, MotivoCancelacion motivo, string? nota, int dniEmpleado)
    {
        Fecha = fecha;
        Motivo = motivo;
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        DniEmpleado = dniEmpleado;
    }
}
