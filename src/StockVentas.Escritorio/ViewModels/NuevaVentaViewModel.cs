using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Ventas → Registrar Venta: se busca el producto (descripción o código de barras), se abre el panel con su
/// detalle (producto, precio unitario, cantidad, precio por cantidad) y, al aceptarlo, queda en la lista de la
/// venta. Después se elige el medio de pago y se registra la venta.
/// Cada botón le envía un mensaje al <see cref="Comercio"/> o a la <see cref="Venta"/> (el carrito);
/// la pantalla no calcula nada por su cuenta.
/// </summary>
public partial class NuevaVentaViewModel : ViewModelBase
{
    private Venta? _carrito;

    [ObservableProperty] private bool _hayCaja;
    [ObservableProperty] private bool _hayLineas;

    // Búsqueda de productos (las coincidencias se muestran debajo de la lupa mientras se escribe)
    [ObservableProperty] private string _busqueda = string.Empty;
    [ObservableProperty] private bool _mostrarSugerencias;
    public ObservableCollection<FilaProducto> Resultados { get; } = new();

    // Panel con el detalle del producto elegido
    private long? _codigoPanel;
    [ObservableProperty] private bool _panelAbierto;
    [ObservableProperty] private string _panelDescripcion = string.Empty;
    [ObservableProperty] private string _panelPrecioTexto = string.Empty;
    [ObservableProperty] private string _panelPromocion = string.Empty;
    [ObservableProperty] private string _panelTotalTexto = string.Empty;
    [ObservableProperty] private string? _panelError;

    /// <summary>Por unidad se escriben unidades; por kg, gramos.</summary>
    [ObservableProperty] private bool _panelPorPeso;

    /// <summary>Sufijo fijo dentro del campo «Cantidad»: «u» (unidades) o «gr» (gramos).</summary>
    [ObservableProperty] private string _sufijoCantidad = "u";

    /// <summary>Cantidad escrita en el panel: solo números (enteros por unidad; gramos, con decimales, por peso).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmarProductoCommand))]
    private string _cantidadTexto = "1";

    /// <summary>La cantidad escrita es válida: «Agregar a la venta» se habilita solo así.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmarProductoCommand))]
    private bool _cantidadValida = true;

    /// <summary>El texto de ayuda de la lista vacía (se oculta si hay productos o si el panel está abierto).</summary>
    public bool MostrarAyudaVacia => !HayLineas && !PanelAbierto;

    partial void OnHayLineasChanged(bool value) => OnPropertyChanged(nameof(MostrarAyudaVacia));
    partial void OnPanelAbiertoChanged(bool value) => OnPropertyChanged(nameof(MostrarAyudaVacia));

    // Carrito
    public ObservableCollection<FilaCarrito> Lineas { get; } = new();

    // Pago
    public ObservableCollection<OpcionMedio> Medios { get; } = new();
    [ObservableProperty] private OpcionMedio? _medio;
    [ObservableProperty] private string _subtotalTexto = Formato.Moneda(0);
    [ObservableProperty] private string _recargoTexto = string.Empty;
    [ObservableProperty] private bool _hayRecargo;
    [ObservableProperty] private string _totalTexto = Formato.Moneda(0);
    [ObservableProperty] private bool _esEfectivo = true;
    [ObservableProperty] private string _montoRecibidoTexto = string.Empty;
    [ObservableProperty] private string _vueltoTexto = string.Empty;
    [ObservableProperty] private string _vueltoMonto = Formato.Moneda(0);
    [ObservableProperty] private bool _faltaDinero;

    // Cuenta corriente
    [ObservableProperty] private bool _esCuentaCorriente;
    [ObservableProperty] private string _busquedaCliente = string.Empty;
    [ObservableProperty] private FilaCliente? _clienteElegido;
    [ObservableProperty] private string _textoCliente = "Elegí un cliente de la lista.";
    [ObservableProperty] private string _nuevoNombre = string.Empty;
    [ObservableProperty] private string _nuevoApellido = string.Empty;
    [ObservableProperty] private string _nuevoDni = string.Empty;
    public ObservableCollection<FilaCliente> Clientes { get; } = new();

    public NuevaVentaViewModel(ContextoApp contexto) : base(contexto)
    {
        foreach (var medio in new[] { MedioPago.Efectivo, MedioPago.Debito, MedioPago.Tarjeta,
                                      MedioPago.Transferencia, MedioPago.QR, MedioPago.CuentaCorriente })
            Medios.Add(new OpcionMedio(medio, Formato.Nombre(medio)));
        Medio = Medios[0];

        Inicializar();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    private void Inicializar()
    {
        var usuario = Contexto.Sesion.Usuario!;
        var caja = Comercio.CajaAbiertaDe(usuario.Dni);
        HayCaja = caja != null;
        if (caja == null)
        {
            Contexto.Sesion.Carrito = null;
            return;
        }

        // El carrito sobrevive al cambio de pantalla; si era de otra caja o ya se confirmó, se empieza uno nuevo.
        var carrito = Contexto.Sesion.Carrito;
        if (carrito == null || carrito.EstaConfirmada || carrito.NumeroCaja != caja.Numero)
            carrito = Contexto.Sesion.Carrito = Comercio.NuevaVenta(usuario);

        _carrito = carrito;
        RefrescarCarrito();
        BuscarProductos();
    }

    [RelayCommand]
    private void IrACaja() => Contexto.IrAMenu?.Invoke(ShellViewModel.TituloCaja);

    // ================= Búsqueda y panel del producto =================

    partial void OnBusquedaChanged(string value) => BuscarProductos();

    private void BuscarProductos()
    {
        Resultados.Clear();
        if (!string.IsNullOrWhiteSpace(Busqueda))
        {
            foreach (var producto in Comercio.BuscarProductos(Busqueda).Take(8))
                Resultados.Add(new FilaProducto(producto, AgregarProducto));
        }
        MostrarSugerencias = Resultados.Count > 0 && !PanelAbierto;
    }

    /// <summary>Elegir un producto de las coincidencias abre su panel.</summary>
    private Task AgregarProducto(FilaProducto fila)
    {
        MensajeError = null;
        var producto = Comercio.BuscarProducto(fila.Codigo);
        if (producto == null) MensajeError = "Ese producto ya no está disponible.";
        else AbrirPanel(producto);
        return Task.CompletedTask;
    }

    /// <summary>Con Enter (o con el lector de códigos de barras) se abre el panel del producto buscado.</summary>
    [RelayCommand]
    private async Task AgregarPorEnterAsync() => await EjecutarAsync(() =>
    {
        MensajeError = null;
        var texto = Busqueda.Trim();
        if (_carrito == null || texto.Length == 0) return Task.CompletedTask;

        var producto = Comercio.BuscarProducto(texto); // sobrecarga: por código de barras
        if (producto == null && Resultados.Count == 1)
            producto = Comercio.BuscarProducto(Resultados[0].Codigo); // sobrecarga: por código interno
        if (producto == null)
        {
            MensajeError = Resultados.Count == 0
                ? "No se encontró ningún producto con eso."
                : "Hay varios productos que coinciden: elegí uno de la lista.";
            return Task.CompletedTask;
        }

        AbrirPanel(producto);
        return Task.CompletedTask;
    });

    private void AbrirPanel(Producto producto)
    {
        _codigoPanel = producto.Codigo;
        PanelDescripcion = producto.Descripcion + (producto.Marca.Length > 0 ? " " + producto.Marca : "");
        // Por peso, el precio se muestra con su referencia («$ 1.950,00 / kg») para que se entienda qué es.
        PanelPrecioTexto = Formato.Precio(producto.PrecioConPromocion, producto.UnidadMedida);
        PanelPromocion = producto.TienePromocion
            ? $"Promoción -{Formato.Porcentaje(producto.PorcentajePromocion)} (antes {Formato.Precio(producto.PrecioFinal, producto.UnidadMedida)})"
            : string.Empty;
        PanelPorPeso = producto.SeVendePorPeso;
        SufijoCantidad = producto.SeVendePorPeso ? "gr" : "u";
        PanelError = producto.Cantidad > 0 ? null : "Este producto no tiene stock: no se puede vender.";
        CantidadTexto = producto.SeVendePorPeso ? string.Empty : "1"; // por peso hay que escribir los gramos
        ActualizarPanel();
        PanelAbierto = true;
        MostrarSugerencias = false;
    }

    partial void OnCantidadTextoChanged(string value)
    {
        // Solo números: las letras no entran (por peso se acepta una coma para los decimales de los gramos).
        var limpio = Entradas.SoloNumeros(value, conDecimales: PanelPorPeso);
        if (limpio != value)
        {
            CantidadTexto = limpio;
            return;
        }
        ActualizarPanel();
    }

    /// <summary>
    /// Lee la cantidad del panel en la unidad del producto: unidades (entero mayor a 0) o, por peso, los gramos
    /// escritos pasados a kg (250 gr = 0,25 kg).
    /// </summary>
    private static bool LeerCantidad(Producto producto, string texto, out decimal cantidad)
    {
        cantidad = 0;
        if (!Entradas.TryNumero(texto, out var escrita) || escrita <= 0) return false;
        cantidad = producto.SeVendePorPeso ? escrita / 1000m : escrita;
        return producto.AceptaCantidad(cantidad);
    }

    /// <summary>
    /// Precio por cantidad: por unidad, cantidad × precio unitario; por peso, gramos × precio por gramo.
    /// Se redondea recién al mostrarlo.
    /// </summary>
    private void ActualizarPanel()
    {
        var producto = _codigoPanel is { } codigo ? Comercio.BuscarProducto(codigo) : null;
        CantidadValida = producto != null && LeerCantidad(producto, CantidadTexto, out _);
        if (producto == null || !CantidadValida)
        {
            PanelTotalTexto = Formato.Moneda(0);
            return;
        }
        Entradas.TryNumero(CantidadTexto, out var escrita);
        var importe = producto.SeVendePorPeso ? escrita * producto.PrecioPorGramo : escrita * producto.PrecioConPromocion;
        PanelTotalTexto = Formato.Moneda(importe);
    }

    /// <summary>Acepta el panel: el producto queda en la lista de la venta.</summary>
    [RelayCommand(CanExecute = nameof(CantidadValida))]
    private void ConfirmarProducto()
    {
        PanelError = null;
        if (_carrito == null || _codigoPanel is not { } codigo) return;

        var producto = Comercio.BuscarProducto(codigo);
        if (producto == null)
        {
            PanelError = "Ese producto ya no está disponible.";
            return;
        }
        if (!LeerCantidad(producto, CantidadTexto, out var cantidad))
        {
            PanelError = producto.SeVendePorPeso
                ? "Escribí cuántos gramos lleva: un número mayor a 0."
                : "Escribí una cantidad válida: un número entero mayor a 0.";
            return;
        }
        try
        {
            _carrito.AnadirProducto(producto, cantidad); // la Venta valida el stock
        }
        catch (ReglaNegocioException ex)
        {
            PanelError = ex.Message;
            return;
        }

        CerrarPanel();
        Busqueda = string.Empty;
        RefrescarCarrito();
    }

    [RelayCommand]
    private void CerrarPanel()
    {
        PanelAbierto = false;
        PanelError = null;
        _codigoPanel = null;
        MostrarSugerencias = Resultados.Count > 0;
    }

    // ================= Lista de la venta =================

    private async Task SumarUna(FilaCarrito fila) => await EjecutarAsync(() =>
    {
        var producto = Comercio.BuscarProducto(fila.Codigo)
            ?? throw new ReglaNegocioException("Ese producto ya no está disponible.");
        _carrito!.AnadirCantidad(producto, 1);
        RefrescarCarrito();
        return Task.CompletedTask;
    });

    private async Task QuitarLinea(FilaCarrito fila) => await EjecutarAsync(() =>
    {
        _carrito!.EliminarProducto(fila.Codigo);
        RefrescarCarrito();
        return Task.CompletedTask;
    });

    private void RefrescarCarrito()
    {
        Lineas.Clear();
        if (_carrito != null)
        {
            foreach (var linea in _carrito.Productos)
                Lineas.Add(new FilaCarrito(linea, SumarUna, QuitarLinea));
        }
        HayLineas = Lineas.Count > 0;
        ActualizarResumen();
    }

    [RelayCommand]
    private async Task VaciarAsync() => await EjecutarAsync(async () =>
    {
        if (!HayLineas) return;
        var confirmado = await Contexto.Dialogos.Confirmar("Vaciar la venta",
            "Se van a sacar todos los productos de la venta. ¿Querés vaciarla?", "Sí, vaciar", "No", peligro: true);
        if (confirmado) EmpezarVentaNueva();
    });

    private void EmpezarVentaNueva()
    {
        var usuario = Contexto.Sesion.Usuario!;
        _carrito = Contexto.Sesion.Carrito = Comercio.NuevaVenta(usuario);
        MontoRecibidoTexto = string.Empty;
        CerrarPanel();
        Busqueda = string.Empty;
        ClienteElegido = null;
        BusquedaCliente = string.Empty;
        MensajeError = null;
        RefrescarCarrito();
        BuscarProductos(); // el stock cambió
    }

    // ================= Pago =================

    partial void OnMedioChanged(OpcionMedio? value) => ActualizarResumen();
    partial void OnMontoRecibidoTextoChanged(string value) => ActualizarResumen();

    private MedioPago MedioActual => Medio?.Medio ?? MedioPago.Efectivo;

    private void ActualizarResumen()
    {
        EsEfectivo = MedioActual == MedioPago.Efectivo;
        EsCuentaCorriente = MedioActual == MedioPago.CuentaCorriente;
        if (EsCuentaCorriente) BuscarClientes();
        if (_carrito == null) return;

        // El recargo de tarjeta lo calcula el Comercio, no la pantalla.
        var resumen = Comercio.CalcularResumen(_carrito, MedioActual);
        SubtotalTexto = Formato.Moneda(resumen.Subtotal);
        HayRecargo = resumen.Recargo > 0;
        var medio = MedioActual == MedioPago.QR ? "QR" : Formato.Nombre(MedioActual).ToLowerInvariant();
        RecargoTexto = $"Incluye recargo por {medio} ({resumen.PorcentajeRecargo:0.##}%): {Formato.Moneda(resumen.Recargo)}";
        TotalTexto = Formato.Moneda(resumen.Total);

        VueltoTexto = string.Empty;
        VueltoMonto = Formato.Moneda(0);
        if (EsEfectivo && Entradas.TryMonto(MontoRecibidoTexto, out var recibido))
        {
            VueltoTexto = recibido >= resumen.Total
                ? $"Vuelto: {Formato.Moneda(recibido - resumen.Total)}"
                : $"Faltan {Formato.Moneda(resumen.Total - recibido)}";
            if (recibido >= resumen.Total) VueltoMonto = Formato.Moneda(recibido - resumen.Total);
        }
        FaltaDinero = VueltoTexto.StartsWith("Faltan", StringComparison.Ordinal);
    }

    // ================= Cliente (cuenta corriente) =================

    partial void OnBusquedaClienteChanged(string value) => BuscarClientes();

    partial void OnClienteElegidoChanged(FilaCliente? value) =>
        TextoCliente = value == null
            ? "Elegí un cliente de la lista."
            : $"Cliente: {value.Nombre} ({value.DeudaTexto})";

    private void BuscarClientes()
    {
        var elegido = ClienteElegido?.Dni;
        Clientes.Clear();
        foreach (var cliente in Comercio.BuscarClientes(BusquedaCliente).Take(8))
            Clientes.Add(new FilaCliente(cliente.Dni, $"{cliente.NombreCompleto} · DNI {cliente.Dni}",
                cliente.Deuda > 0 ? $"debe {Formato.Moneda(cliente.Deuda)}" : "sin deuda"));
        ClienteElegido = Clientes.FirstOrDefault(c => c.Dni == elegido) ?? ClienteElegido;
    }

    [RelayCommand]
    private async Task CrearClienteAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = null;
        if (!Entradas.TryEntero(NuevoDni, out var dni))
        {
            MensajeError = "El DNI del cliente debe tener solo números.";
            return;
        }

        var usuario = Contexto.Sesion.Usuario;
        var (nombre, apellido) = (NuevoNombre, NuevoApellido);
        Contexto.Servicios.Ejecutar(c => c.AnadirCliente(usuario, nombre, apellido, dni));

        NuevoNombre = NuevoApellido = NuevoDni = string.Empty;
        BusquedaCliente = dni.ToString();
        BuscarClientes();
        ClienteElegido = Clientes.FirstOrDefault(c => c.Dni == dni);
        await Task.CompletedTask;
    });

    // ================= Confirmar =================

    [RelayCommand]
    private async Task ConfirmarAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = null;
        if (_carrito == null) return;

        decimal? recibido = null;
        if (EsEfectivo)
        {
            if (!Entradas.TryMonto(MontoRecibidoTexto, out var monto))
            {
                MensajeError = "Escribí en «Entrega» cuánto dinero te dieron, con números (por ejemplo 5000).";
                return;
            }
            recibido = monto;
        }

        int? dniCliente = null;
        if (EsCuentaCorriente)
        {
            if (ClienteElegido == null)
            {
                MensajeError = "Para vender en cuenta corriente tenés que elegir un cliente.";
                return;
            }
            dniCliente = ClienteElegido.Dni;
        }

        var usuario = Contexto.Sesion.Usuario;
        var medio = MedioActual;
        var carrito = _carrito;
        var copiaDelCarrito = carrito.Productos.Select(l => (l.CodigoProducto, l.Cantidad)).ToList();

        Venta venta;
        try
        {
            venta = Contexto.Servicios.Ejecutar(c => c.ConfirmarVenta(usuario, carrito, medio, dniCliente, recibido));
        }
        catch (AlmacenamientoException)
        {
            // No se pudo guardar: el comercio volvió a leerse del archivo y la venta no se registró.
            // Se arma un carrito nuevo con los mismos productos para que se pueda reintentar.
            ReconstruirCarrito(copiaDelCarrito);
            throw;
        }

        var ticket = Comercio.TicketVenta(venta.NumeroVenta);
        EmpezarVentaNueva();
        await Contexto.Dialogos.MostrarTicket(ticket, $"ticket-{venta.NumeroVenta:D6}.txt");
    });

    private void ReconstruirCarrito(IEnumerable<(long Codigo, decimal Cantidad)> productos)
    {
        var usuario = Contexto.Sesion.Usuario!;
        var nuevo = Comercio.NuevaVenta(usuario);
        foreach (var (codigo, cantidad) in productos)
        {
            var producto = Comercio.BuscarProducto(codigo);
            if (producto == null) continue;
            try { nuevo.AnadirProducto(producto, cantidad); }
            catch (ReglaNegocioException) { /* si ya no alcanza el stock, se omite */ }
        }
        _carrito = Contexto.Sesion.Carrito = nuevo;
        RefrescarCarrito();
        BuscarProductos();
    }
}
