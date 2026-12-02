namespace StockVentas.Core.Modelos;

/// <summary>Comercio: cajas, ventas y cancelaciones.</summary>
public partial class Comercio
{
    // ================= Consultas =================

    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<Caja> Cajas => _cajas;

    public Caja? CajaAbiertaDe(int dniEmpleado) => _cajas.FirstOrDefault(c => c.DniEmpleado == dniEmpleado && c.EstaAbierta);

    public IReadOnlyList<Caja> CajasAbiertas => _cajas.Where(c => c.EstaAbierta).OrderBy(c => c.Numero).ToList();

    public Caja? BuscarCaja(int numero) => _cajas.FirstOrDefault(c => c.Numero == numero);

    /// <summary>Todas las ventas de todas las cajas.</summary>
    public IEnumerable<Venta> Ventas => _cajas.SelectMany(c => c.Ventas);

    public Venta? BuscarVenta(int numeroVenta) => Ventas.FirstOrDefault(v => v.NumeroVenta == numeroVenta);

    /// <summary>calcularSaldo(empleado) del diagrama: todas las cajas del empleado.</summary>
    public SaldoCaja CalcularSaldo(int dniEmpleado) => CalcularSaldo(dniEmpleado, null, null);

    /// <summary>SOBRECARGA: lo mismo, pero solo dentro de un período.</summary>
    public SaldoCaja CalcularSaldo(int dniEmpleado, DateTime? desde, DateTime? hasta) =>
        _cajas.Where(c => c.DniEmpleado == dniEmpleado)
              .Aggregate(SaldoCaja.Cero, (total, caja) => total + caja.CalcularSaldo(desde, hasta));

    // ================= Abrir y cerrar cajas =================

    /// <summary>abrirCaja() del diagrama. Cada empleado abre la suya; el administrador no tiene caja.</summary>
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

    /// <summary>cerrarCaja() del diagrama: el empleado cierra la suya con el efectivo contado. Hace una copia de seguridad antes.</summary>
    public Caja CerrarCaja(Empleado? usuario, decimal efectivoContado)
    {
        var empleado = ExigirVendedor(usuario);
        var caja = CajaAbiertaDe(empleado.Dni) ?? throw new ReglaNegocioException("No tenés una caja abierta.");
        Validador.MontoNoNegativo(efectivoContado, "El efectivo contado");

        HacerCopia("antes-de-cerrar-caja");
        caja.Cerrar(_reloj.Ahora, empleado.Dni, efectivoContado);
        return caja;
    }

    /// <summary>
    /// «Salidas»: el empleado retira efectivo de su caja física y deja anotado el monto y el motivo. Queda guardado en
    /// la caja (el administrador lo ve en el historial de cajas) y en el registro de operaciones.
    /// </summary>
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

    /// <summary>
    /// Arreglos para datos guardados con versiones anteriores del programa: cierra las cajas que le quedaron abiertas
    /// al administrador y unifica las categorías escritas a mano. Devuelve cuántos cambios hizo (si hizo, hay que guardar).
    /// </summary>
    public int ActualizarDatosAnteriores() => CerrarCajasDelAdministrador() + UnificarCategorias();

    /// <summary>
    /// Categorías escritas a mano antes de que existiera la lista («Embutido», «Panaficado»): pasan a la de la lista
    /// («Embutidos», «Panificados»), así no aparecen repetidas al elegir. Queda anotado en el registro de operaciones.
    /// </summary>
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

    /// <summary>
    /// Para datos de versiones anteriores, cuando el administrador también tenía caja: si le quedó una abierta,
    /// se cierra sola con el efectivo que debería haber (sin diferencia) y queda anotado en el registro de operaciones.
    /// Devuelve cuántas cerró.
    /// </summary>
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

    /// <summary>modificarCaja() del diagrama: solo el administrador, con copia previa y motivo.</summary>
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

    // ================= Ventas =================

    /// <summary>Empieza una venta nueva (carrito). Vende el empleado que tenga su caja abierta (el administrador no vende).</summary>
    public Venta NuevaVenta(Empleado? usuario)
    {
        var empleado = ExigirVendedor(usuario);
        var caja = CajaAbiertaDe(empleado.Dni) ?? throw new ReglaNegocioException("Para vender primero tenés que abrir tu caja.");
        return new Venta(empleado.Dni, caja.Numero);
    }

    /// <summary>Muestra el total antes de confirmar, con el recargo si el medio de pago es tarjeta.</summary>
    public ResumenPago CalcularResumen(Venta venta, MedioPago medioPago)
    {
        var subtotal = venta.Subtotal;
        var porcentaje = PorcentajeRecargo(medioPago);
        var recargo = Calculo.Redondear(subtotal * porcentaje / 100m);
        return new ResumenPago(subtotal, porcentaje, recargo, subtotal + recargo);
    }

    /// <summary>
    /// registrarVenta() del diagrama. Primero se valida todo; si algo no cumple, no se cambia nada.
    /// Después se envían los mensajes: la venta se confirma, cada producto descuenta su stock, la caja
    /// registra la venta y, si es a cuenta corriente, el cliente suma la deuda.
    /// </summary>
    public Venta ConfirmarVenta(Empleado? usuario, Venta carrito, MedioPago medioPago, int? dniCliente = null, decimal? montoRecibido = null)
    {
        // 1) Validar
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

        // 2) Enviar los mensajes a cada objeto
        carrito.Confirmar(++_ultimoNumeroVenta, _reloj.Ahora, medioPago, cliente?.Dni, resumen, montoRecibido);
        foreach (var (producto, cantidad) in productos)
            producto.DescontarStock(cantidad);
        caja.RegistrarVenta(carrito);
        if (medioPago == MedioPago.CuentaCorriente)
            cliente!.CargarCompraDeVenta(SiguienteIdMovimiento(), carrito);

        // Vender un producto vencido se permite, pero queda anotado quién lo vendió (aparece en Advertencias).
        foreach (var (producto, cantidad) in productos.Where(x => x.Producto.EstaVencido(carrito.FechaVenta)))
            Registrar(empleado, AccionVentaVencido,
                $"{empleado.NombreCompleto} vendió «{producto.Descripcion}» × {Formato.CantidadCorta(cantidad, producto.UnidadMedida)} en la venta N° {carrito.NumeroVenta}. " +
                $"El producto venció el {Formato.Dia(producto.FechaVencimiento!.Value)}.");

        return carrito;
    }

    /// <summary>
    /// cancelarVenta() del diagrama. Solo quien hizo la venta y con su caja abierta.
    /// Aplica las reglas del motivo elegido y hace una copia de seguridad antes.
    /// </summary>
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

        // Devolución: el stock vuelve. Fallido y Vencido: el stock no vuelve.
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

    /// <summary>
    /// ticketVenta() del diagrama: el comercio busca la venta y le pide su texto. Las ventas en cuenta corriente no
    /// generan comprobante de pago (se ven en la cuenta del cliente).
    /// </summary>
    public string TicketVenta(int numeroVenta)
    {
        var venta = BuscarVenta(numeroVenta) ?? throw new ReglaNegocioException("No se encontró esa venta.");
        if (!venta.TieneComprobante)
            throw new ReglaNegocioException("Las ventas en cuenta corriente no generan comprobante de pago: quedan anotadas en la cuenta del cliente.");
        return venta.GenerarTicket();
    }
}
