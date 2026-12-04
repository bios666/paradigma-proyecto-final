namespace StockVentas.Core.Modelos;

public partial class Comercio
{
    [JsonIgnore]
    public IReadOnlyList<Caja> Cajas => _cajas;

    public Caja? CajaAbiertaDe(int dniEmpleado) => _cajas.FirstOrDefault(c => c.DniEmpleado == dniEmpleado && c.EstaAbierta);

    public IReadOnlyList<Caja> CajasAbiertas => _cajas.Where(c => c.EstaAbierta).OrderBy(c => c.Numero).ToList();

    public Caja? BuscarCaja(int numero) => _cajas.FirstOrDefault(c => c.Numero == numero);

    public IEnumerable<Venta> Ventas => _cajas.SelectMany(c => c.Ventas);

    public Venta? BuscarVenta(int numeroVenta) => Ventas.FirstOrDefault(v => v.NumeroVenta == numeroVenta);

    // POLIMORFISMO (SOBRECARGA, polimorfismo estático): CalcularSaldo de todas las cajas del empleado,
    // o solo dentro de un período.
    public SaldoCaja CalcularSaldo(int dniEmpleado) => CalcularSaldo(dniEmpleado, null, null);

    public SaldoCaja CalcularSaldo(int dniEmpleado, DateTime? desde, DateTime? hasta) =>
        _cajas.Where(c => c.DniEmpleado == dniEmpleado)
              .Aggregate(SaldoCaja.Cero, (total, caja) => total + caja.CalcularSaldo(desde, hasta));

    public Caja AbrirCaja(Empleado? usuario, decimal montoInicial)
    {
        var empleado = ExigirVendedor(usuario);
        if (CajaAbiertaDe(empleado.Dni) != null)
            throw new ReglaNegocioException("Ya tenés una caja abierta. Un empleado solo puede tener una caja abierta a la vez.");

        var caja = new Caja(_ultimoNumeroCaja + 1, empleado.Dni, empleado.Dni, _reloj.Ahora, montoInicial);
        _ultimoNumeroCaja = caja.Numero;
        _cajas.Add(caja);
        return caja;
    }

    public Caja CerrarCaja(Empleado? usuario, decimal efectivoContado)
    {
        var empleado = ExigirVendedor(usuario);
        var caja = CajaAbiertaDe(empleado.Dni) ?? throw new ReglaNegocioException("No tenés una caja abierta.");
        Validador.MontoNoNegativo(efectivoContado, "El efectivo contado");

        HacerCopia("antes-de-cerrar-caja");
        caja.Cerrar(_reloj.Ahora, empleado.Dni, efectivoContado);
        return caja;
    }

    public SalidaCaja RegistrarSalida(Empleado? usuario, decimal monto, string? motivo)
    {
        var empleado = ExigirVendedor(usuario);
        var caja = CajaAbiertaDe(empleado.Dni)
            ?? throw new ReglaNegocioException("Para registrar una salida de dinero primero tenés que abrir tu caja.");

        var salida = caja.RegistrarSalida(_reloj.Ahora, monto, motivo, empleado.Dni);
        Registrar(empleado, "Salida de dinero",
            $"Caja N° {caja.Numero}: {empleado.NombreCompleto} retiró {Formato.Moneda(salida.Monto)}. Motivo: {salida.Motivo}.");
        return salida;
    }

    public int ActualizarDatosAnteriores() => CerrarCajasDelAdministrador() + UnificarCategorias();

    public int UnificarCategorias()
    {
        var cambios = new List<string>();
        foreach (var producto in _productos)
        {
            if (producto.UnificarCategoria() is { } anterior)
                cambios.Add($"«{producto.Descripcion}»: {anterior} → {producto.Categoria}");
        }
        if (cambios.Count > 0)
            Registrar(null, "Categorías unificadas", string.Join("; ", cambios) + ".");
        return cambios.Count;
    }

    public int CerrarCajasDelAdministrador()
    {
        var admin = _empleados.OfType<Administrador>().FirstOrDefault();
        if (admin == null) return 0;

        var abiertas = _cajas.Where(c => c.EstaAbierta && c.DniEmpleado == admin.Dni).ToList();
        foreach (var caja in abiertas)
        {
            var esperado = Math.Max(0m, caja.CalcularSaldo().SaldoEfectivo);
            caja.Cerrar(_reloj.Ahora, admin.Dni, esperado);
            Registrar(admin, "Caja del administrador cerrada",
                $"Caja N° {caja.Numero}: el administrador ya no tiene caja, así que se cerró sola con el efectivo esperado ({Formato.Moneda(esperado)}).");
        }
        return abiertas.Count;
    }

    public Caja ModificarCaja(Empleado? usuario, int numeroCaja, decimal nuevoMontoInicial, decimal? nuevoEfectivoContado, string motivo)
    {
        var admin = ExigirAdministrador(usuario);
        var caja = BuscarCaja(numeroCaja) ?? throw new ReglaNegocioException("No se encontró esa caja.");
        motivo = Validador.TextoObligatorio(motivo, "El motivo");

        var antes = DescribirMontos(caja);
        HacerCopia("antes-de-modificar-caja");
        caja.Modificar(nuevoMontoInicial, nuevoEfectivoContado, motivo, _reloj.Ahora);
        Registrar(admin, "Caja modificada",
            $"Caja N° {caja.Numero}: antes ({antes}), ahora ({DescribirMontos(caja)}). Motivo: {motivo}.");
        return caja;
    }

    private static string DescribirMontos(Caja caja) =>
        $"inicial {Formato.Moneda(caja.MontoInicial)}, contado {(caja.EfectivoContado is { } contado ? Formato.Moneda(contado) : "-")}";

    public Venta NuevaVenta(Empleado? usuario)
    {
        var empleado = ExigirVendedor(usuario);
        var caja = CajaAbiertaDe(empleado.Dni) ?? throw new ReglaNegocioException("Para vender primero tenés que abrir tu caja.");
        return new Venta(empleado.Dni, caja.Numero);
    }

    public ResumenPago CalcularResumen(Venta venta, MedioPago medioPago)
    {
        var subtotal = venta.Subtotal;
        var porcentaje = PorcentajeRecargo(medioPago);
        var recargo = Calculo.Redondear(subtotal * porcentaje / 100m);
        return new ResumenPago(subtotal, porcentaje, recargo, subtotal + recargo);
    }

    public Venta ConfirmarVenta(Empleado? usuario, Venta carrito, MedioPago medioPago, int? dniCliente = null, decimal? montoRecibido = null)
    {
        var empleado = ExigirVendedor(usuario);
        if (carrito.EstaConfirmada)
            throw new ReglaNegocioException("Esta venta ya fue confirmada.");
        if (carrito.DniEmpleado != empleado.Dni)
            throw new ReglaNegocioException("Esta venta pertenece a otro empleado.");

        var caja = CajaAbiertaDe(empleado.Dni);
        if (caja == null || caja.Numero != carrito.NumeroCaja)
            throw new ReglaNegocioException("La caja de esta venta ya no está abierta.");
        if (carrito.Productos.Count == 0)
            throw new ReglaNegocioException("Agregá al menos un producto a la venta.");

        var productos = new List<(Producto Producto, decimal Cantidad)>();
        foreach (var linea in carrito.Productos)
        {
            var producto = BuscarProducto(linea.CodigoProducto)
                ?? throw new ReglaNegocioException($"El producto «{linea.Descripcion}» ya no está disponible.");
            producto.ValidarDisponible(linea.Cantidad, 0);
            productos.Add((producto, linea.Cantidad));
        }

        Cliente? cliente = null;
        if (medioPago == MedioPago.CuentaCorriente && dniCliente == null)
            throw new ReglaNegocioException("Para vender en cuenta corriente tenés que elegir un cliente.");
        if (dniCliente is { } dni)
            cliente = BuscarCliente(dni) ?? throw new ReglaNegocioException("No se encontró ese cliente.");

        var resumen = CalcularResumen(carrito, medioPago);
        if (medioPago == MedioPago.Efectivo)
        {
            if (montoRecibido == null)
                throw new ReglaNegocioException("Ingresá cuánto dinero te dieron.");
            if (montoRecibido.Value < resumen.Total)
                throw new ReglaNegocioException(
                    $"El monto recibido ({Formato.Moneda(montoRecibido.Value)}) no alcanza para el total ({Formato.Moneda(resumen.Total)}).");
        }
        else
        {
            montoRecibido = null;
        }

        carrito.Confirmar(++_ultimoNumeroVenta, _reloj.Ahora, medioPago, cliente?.Dni, resumen, montoRecibido);
        foreach (var (producto, cantidad) in productos)
            producto.DescontarStock(cantidad);
        caja.RegistrarVenta(carrito);
        if (medioPago == MedioPago.CuentaCorriente)
            cliente!.CargarCompraDeVenta(SiguienteIdMovimiento(), carrito);

        foreach (var (producto, cantidad) in productos.Where(x => x.Producto.EstaVencido(carrito.FechaVenta)))
            Registrar(empleado, AccionVentaVencido,
                $"{empleado.NombreCompleto} vendió «{producto.Descripcion}» × {Formato.CantidadCorta(cantidad, producto.UnidadMedida)} en la venta N° {carrito.NumeroVenta}. " +
                $"El producto venció el {Formato.Dia(producto.FechaVencimiento!.Value)}.");

        return carrito;
    }

    public ResultadoCancelacion CancelarVenta(Empleado? usuario, int numeroVenta, MotivoCancelacion motivo, string? nota = null)
    {
        var empleado = ExigirVendedor(usuario);
        var venta = BuscarVenta(numeroVenta) ?? throw new ReglaNegocioException("No se encontró esa venta.");
        if (venta.EstaCancelada)
            throw new ReglaNegocioException("Esa venta ya está cancelada.");
        if (venta.DniEmpleado != empleado.Dni)
            throw new ReglaNegocioException("Solo podés cancelar tus propias ventas.");

        var caja = CajaAbiertaDe(empleado.Dni);
        if (caja == null || caja.Numero != venta.NumeroCaja)
            throw new ReglaNegocioException(
                "Solo se pueden cancelar ventas de tu caja abierta. Si la caja ya se cerró, pedile al administrador que la corrija.");

        HacerCopia($"antes-de-cancelar-venta-{numeroVenta}");

        if (motivo == MotivoCancelacion.Devolucion)
        {
            foreach (var linea in venta.Productos)
                _productos.FirstOrDefault(p => p.Codigo == linea.CodigoProducto)?.DevolverStock(linea.Cantidad);
        }

        string? aviso = null;
        if (venta.MedioPago == MedioPago.CuentaCorriente && venta.DniCliente is { } dniCliente &&
            _clientes.FirstOrDefault(c => c.Dni == dniCliente) is { } cliente)
        {
            var deudaAntes = cliente.Deuda;
            var aplicado = deudaAntes > 0
                ? cliente.RevertirCompraDeVenta(SiguienteIdMovimiento(), _reloj.Ahora, venta, empleado.Dni)
                : 0;
            if (aplicado < venta.Total)
                aviso = $"El cliente ya había pagado una parte de esta compra: se restaron {Formato.Moneda(aplicado)} de su deuda y quedó en {Formato.Moneda(cliente.Deuda)}.";
        }

        venta.Cancelar(_reloj.Ahora, motivo, nota, empleado.Dni);
        Registrar(empleado, "Venta cancelada",
            $"Venta N° {venta.NumeroVenta} por {Formato.Moneda(venta.Total)}. Motivo: {Formato.Nombre(motivo)}.");
        return new ResultadoCancelacion(venta, aviso);
    }

    public string TicketVenta(int numeroVenta)
    {
        var venta = BuscarVenta(numeroVenta) ?? throw new ReglaNegocioException("No se encontró esa venta.");
        if (!venta.TieneComprobante)
            throw new ReglaNegocioException("Las ventas en cuenta corriente no generan comprobante de pago: quedan anotadas en la cuenta del cliente.");
        return venta.GenerarTicket();
    }
}
