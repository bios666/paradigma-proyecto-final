namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA: un Cliente «es una» Persona.
/// ENCAPSULAMIENTO: la deuda no se puede cambiar desde afuera. Solo cambia con los métodos de la
/// cuenta corriente, que además dejan anotado un <see cref="MovimientoCuenta"/>.
/// COMPOSICIÓN: los movimientos son parte del cliente (los crea él y se exponen solo para leer).
/// </summary>
public class Cliente : Persona
{
    [JsonInclude] public decimal Deuda { get; private set; }
    [JsonInclude] public bool Activo { get; private set; } = true;

    [JsonInclude, JsonPropertyName("Movimientos")]
    private List<MovimientoCuenta> _movimientos = new();

    [JsonConstructor]
    private Cliente() { }

    internal Cliente(string nombre, string apellido, int dni) : base(nombre, apellido, dni) { }

    public override string Rol => "Cliente";

    public override string MostrarInfo() => $"{base.MostrarInfo()} - Deuda: {Formato.Moneda(Deuda)}";

    /// <summary>consultarCuenta() del diagrama: los movimientos, del más nuevo al más viejo.</summary>
    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<MovimientoCuenta> Movimientos =>
        _movimientos.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).ToList();

    public MovimientoCuenta? BuscarMovimiento(int id) => _movimientos.FirstOrDefault(m => m.Id == id);

    // ---- anadirDeuda / restarDeuda del diagrama (privados: siempre van con un movimiento) ----

    private void AnadirDeuda(decimal monto)
    {
        Validador.MontoPositivo(monto, "El monto de la deuda");
        Deuda += monto;
    }

    private void RestarDeuda(decimal monto)
    {
        Validador.MontoPositivo(monto, "El monto del pago");
        if (monto > Deuda)
            throw new ReglaNegocioException(
                $"El monto ({Formato.Moneda(monto)}) supera la deuda actual del cliente ({Formato.Moneda(Deuda)}).");
        Deuda -= monto;
    }

    // ---- Cuenta corriente ----

    internal void CargarCompraDeVenta(int idMovimiento, Venta venta)
    {
        AnadirDeuda(venta.Total);
        _movimientos.Add(new MovimientoCuenta(idMovimiento, venta.FechaVenta, TipoMovimiento.CompraVenta, venta.Total,
            $"Venta N° {venta.NumeroVenta}", venta.DniEmpleado, venta.NumeroVenta, venta.NumeroCaja));
    }

    /// <summary>
    /// Al cancelar una venta a cuenta corriente se resta su total de la deuda. Si el cliente ya pagó una
    /// parte, solo se resta lo que queda. Devuelve cuánto se restó.
    /// </summary>
    internal decimal RevertirCompraDeVenta(int idMovimiento, DateTime fecha, Venta venta, int dniEmpleado)
    {
        var aplicado = Math.Min(Deuda, venta.Total);
        if (aplicado <= 0) return 0;

        RestarDeuda(aplicado);
        _movimientos.Add(new MovimientoCuenta(idMovimiento, fecha, TipoMovimiento.AnulacionCompra, aplicado,
            $"Cancelación de la venta N° {venta.NumeroVenta}", dniEmpleado, venta.NumeroVenta, venta.NumeroCaja));
        return aplicado;
    }

    /// <summary>
    /// El cliente entrega dinero: se resta de la deuda. Si lo cobró un empleado se anota en qué caja entró; si lo
    /// recibió el administrador (que no tiene caja), la caja queda vacía.
    /// </summary>
    internal MovimientoCuenta Pagar(int idMovimiento, DateTime fecha, decimal monto, int? numeroCaja, int dniEmpleado,
        string descripcion = "Pago de cuenta corriente")
    {
        RestarDeuda(monto);
        var movimiento = new MovimientoCuenta(idMovimiento, fecha, TipoMovimiento.Pago, monto,
            descripcion, dniEmpleado, numeroCaja: numeroCaja);
        _movimientos.Add(movimiento);
        return movimiento;
    }

    internal MovimientoCuenta CargarCompraManual(int idMovimiento, DateTime fecha, decimal monto, string descripcion, int dniAdministrador)
    {
        descripcion = Validador.TextoObligatorio(descripcion, "La descripción");
        AnadirDeuda(monto);
        var movimiento = new MovimientoCuenta(idMovimiento, fecha, TipoMovimiento.CompraManual, monto, descripcion, dniAdministrador);
        _movimientos.Add(movimiento);
        return movimiento;
    }

    /// <summary>Corrige una compra cargada a mano. Devuelve el monto anterior.</summary>
    internal decimal ModificarCompraManual(int idMovimiento, decimal nuevoMonto, string nuevaDescripcion)
    {
        var movimiento = CompraManualVigente(idMovimiento);
        Validador.MontoPositivo(nuevoMonto, "El monto");
        nuevaDescripcion = Validador.TextoObligatorio(nuevaDescripcion, "La descripción");

        var diferencia = nuevoMonto - movimiento.Monto;
        if (diferencia < 0 && Deuda < -diferencia)
            throw new ReglaNegocioException(
                $"No se puede bajar el monto en {Formato.Moneda(-diferencia)}: la deuda actual del cliente es {Formato.Moneda(Deuda)} porque ya pagó una parte.");

        if (diferencia > 0) AnadirDeuda(diferencia);
        else if (diferencia < 0) RestarDeuda(-diferencia);

        var anterior = movimiento.Monto;
        movimiento.Corregir(nuevoMonto, nuevaDescripcion);
        return anterior;
    }

    internal MovimientoCuenta AnularCompraManual(int idMovimiento, string motivo)
    {
        var movimiento = CompraManualVigente(idMovimiento);
        motivo = Validador.TextoObligatorio(motivo, "El motivo");
        if (Deuda < movimiento.Monto)
            throw new ReglaNegocioException(
                $"No se puede anular: la deuda actual del cliente es {Formato.Moneda(Deuda)} porque ya pagó una parte de esta compra.");

        RestarDeuda(movimiento.Monto);
        movimiento.Anular(motivo);
        return movimiento;
    }

    internal void Reactivar(string nombre, string apellido)
    {
        CambiarNombre(nombre, apellido);
        Activo = true;
    }

    internal void DarDeBaja()
    {
        if (Deuda > 0)
            throw new ReglaNegocioException(
                $"{NombreCompleto} tiene una deuda de {Formato.Moneda(Deuda)}. Tiene que saldarla antes de darlo de baja.");
        Activo = false;
    }

    private MovimientoCuenta CompraManualVigente(int id)
    {
        var movimiento = BuscarMovimiento(id) ?? throw new ReglaNegocioException("No se encontró ese movimiento.");
        if (movimiento.Tipo != TipoMovimiento.CompraManual)
            throw new ReglaNegocioException(
                "Solo se pueden corregir o anular las compras cargadas a mano. Las ventas se corrigen cancelando la venta.");
        if (movimiento.Anulado)
            throw new ReglaNegocioException("Ese movimiento ya fue anulado.");
        return movimiento;
    }
}
