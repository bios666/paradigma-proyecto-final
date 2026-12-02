using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Clientes y cuenta corriente. Solo el administrador da de alta clientes (abre la cuenta corriente). El empleado
/// solo cambia la deuda: cobra entregas de dinero, que entran como efectivo en su caja (tiene que tenerla abierta).
/// El administrador también registra entregas (no tiene caja: solo baja la deuda), carga compras a mano, las anula
/// y da de baja a clientes sin deuda.
/// Cada botón le envía un mensaje al <see cref="Comercio"/>; la pantalla no calcula deudas.
/// </summary>
public partial class ClientesViewModel : ViewModelBase
{
    private int? _dniElegido;

    public ObservableCollection<FilaClienteCuenta> Filas { get; } = new();
    public ObservableCollection<FilaMovimiento> Movimientos { get; } = new();

    public bool EsAdministrador { get; }

    /// <summary>El empleado la ve como «Cuentas Corrientes»; el administrador, como «Clientes».</summary>
    public string Titulo { get; }

    /// <summary>El empleado cobra y el dinero entra en su caja; el administrador registra la entrega (no tiene caja).</summary>
    public string EtiquetaPago { get; }
    public string TextoBotonPago { get; }

    [ObservableProperty] private string _busqueda = string.Empty;
    [ObservableProperty] private bool _hayClientes;
    [ObservableProperty] private string _resumenDeudas = string.Empty;
    [ObservableProperty] private string? _mensajeOk;

    // Alta de cliente
    [ObservableProperty] private string _nuevoNombre = string.Empty;
    [ObservableProperty] private string _nuevoApellido = string.Empty;
    [ObservableProperty] private string _nuevoDni = string.Empty;

    // Cuenta del cliente elegido
    [ObservableProperty] private bool _hayElegido;
    [ObservableProperty] private string _tituloCuenta = string.Empty;
    [ObservableProperty] private string _deudaTexto = string.Empty;
    [ObservableProperty] private bool _hayMovimientos;
    [ObservableProperty] private string _montoPagoTexto = string.Empty;
    [ObservableProperty] private string _montoCompraTexto = string.Empty;
    [ObservableProperty] private string _descripcionCompra = string.Empty;
    [ObservableProperty] private string _motivoAnulacion = string.Empty;

    public ClientesViewModel(ContextoApp contexto) : base(contexto)
    {
        var usuario = contexto.Sesion.Usuario!;
        EsAdministrador = usuario.EsAdministrador;
        Titulo = EsAdministrador ? "Clientes" : "Cuentas Corrientes";
        EtiquetaPago = EsAdministrador
            ? "Registrar una entrega de dinero (se resta de la deuda; no entra en ninguna caja)"
            : "Cobrar una entrega de dinero (se resta de la deuda y entra como efectivo en tu caja)";
        TextoBotonPago = EsAdministrador ? "Registrar entrega" : "Cobrar";
        Actualizar();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    partial void OnBusquedaChanged(string value) => Actualizar();

    private void Actualizar()
    {
        Filas.Clear();
        foreach (var cliente in Comercio.BuscarClientes(Busqueda).Take(60))
            Filas.Add(new FilaClienteCuenta(cliente, Ver));
        HayClientes = Filas.Count > 0;

        var conDeuda = Comercio.ClientesConDeuda;
        ResumenDeudas = conDeuda.Count == 0
            ? "Ningún cliente tiene deuda."
            : $"Clientes con deuda: {conDeuda.Count} · Deuda total: {Formato.Moneda(conDeuda.Sum(c => c.Deuda))}";

        MostrarCuenta();
    }

    private Task Ver(FilaClienteCuenta fila)
    {
        _dniElegido = fila.Dni;
        MensajeError = MensajeOk = null;
        MostrarCuenta();
        return Task.CompletedTask;
    }

    private void MostrarCuenta()
    {
        Movimientos.Clear();
        var cliente = _dniElegido is { } dni ? Comercio.BuscarCliente(dni) : null;
        HayElegido = cliente != null;
        if (cliente == null)
        {
            _dniElegido = null;
            return;
        }

        TituloCuenta = $"Cuenta de {cliente.NombreCompleto} (DNI {cliente.Dni})";
        DeudaTexto = cliente.Deuda > 0 ? $"Debe {Formato.Moneda(cliente.Deuda)}" : "No debe nada";
        foreach (var movimiento in cliente.Movimientos.Take(100))
            Movimientos.Add(new FilaMovimiento(movimiento, EsAdministrador, Anular));
        HayMovimientos = Movimientos.Count > 0;
    }

    [RelayCommand]
    private async Task CrearClienteAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (!Entradas.TryEntero(NuevoDni, out var dni))
        {
            MensajeError = "El DNI del cliente debe tener solo números.";
            return;
        }

        var usuario = Contexto.Sesion.Usuario;
        var (nombre, apellido) = (NuevoNombre, NuevoApellido);
        var cliente = Contexto.Servicios.Ejecutar(c => c.AnadirCliente(usuario, nombre, apellido, dni));

        NuevoNombre = NuevoApellido = NuevoDni = string.Empty;
        _dniElegido = cliente.Dni;
        MensajeOk = $"Se agregó a {cliente.NombreCompleto}.";
        Busqueda = string.Empty;
        Actualizar();
        await Task.CompletedTask;
    });

    [RelayCommand]
    private async Task CobrarPagoAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_dniElegido is not { } dni) return;
        if (!Entradas.TryMonto(MontoPagoTexto, out var monto))
        {
            MensajeError = "Escribí cuánto dinero entregó el cliente, con números (por ejemplo 2500).";
            return;
        }

        var usuario = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c => c.RegistrarPago(usuario, dni, monto));

        MontoPagoTexto = string.Empty;
        var deuda = Comercio.BuscarCliente(dni)?.Deuda ?? 0;
        var queda = deuda > 0 ? $"Ahora debe {Formato.Moneda(deuda)}." : "Ya no debe nada.";
        MensajeOk = EsAdministrador
            ? $"Se registró la entrega de {Formato.Moneda(monto)}. {queda}"
            : $"Se cobró {Formato.Moneda(monto)}. Entró como efectivo en tu caja. {queda}";
        Actualizar();
        await Task.CompletedTask;
    });

    [RelayCommand]
    private async Task CargarCompraAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_dniElegido is not { } dni) return;
        if (!Entradas.TryMonto(MontoCompraTexto, out var monto))
        {
            MensajeError = "Escribí el monto de la compra, con números (por ejemplo 8000).";
            return;
        }

        var admin = Contexto.Sesion.Usuario;
        var descripcion = DescripcionCompra;
        Contexto.Servicios.Ejecutar(c => c.RegistrarCompraManual(admin, dni, monto, descripcion));

        MontoCompraTexto = DescripcionCompra = string.Empty;
        MensajeOk = $"Se cargó la compra de {Formato.Moneda(monto)} a la cuenta del cliente.";
        Actualizar();
        await Task.CompletedTask;
    });

    private async Task Anular(FilaMovimiento fila) => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (string.IsNullOrWhiteSpace(MotivoAnulacion))
        {
            MensajeError = "Para anular una compra escribí el motivo en el campo «Motivo de la anulación».";
            return;
        }

        var confirmado = await Contexto.Dialogos.Confirmar("Anular la compra",
            $"¿Querés anular «{fila.Descripcion}» por {fila.MontoTexto.TrimStart('+', ' ')}? Se resta de la deuda del cliente.",
            "Sí, anular", "No", peligro: true);
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        var motivo = MotivoAnulacion;
        Contexto.Servicios.Ejecutar(c => c.AnularCompraManual(admin, fila.Id, motivo));

        MotivoAnulacion = string.Empty;
        MensajeOk = "La compra se anuló.";
        Actualizar();
    });

    [RelayCommand]
    private async Task DarDeBajaAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (_dniElegido is not { } dni) return;
        var cliente = Comercio.BuscarCliente(dni);
        if (cliente == null) return;

        var confirmado = await Contexto.Dialogos.Confirmar("Dar de baja al cliente",
            $"¿Querés dar de baja a {cliente.NombreCompleto}? Sus ventas anteriores se conservan.",
            "Sí, dar de baja", "No", peligro: true);
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c => c.BorrarCliente(admin, dni));
        _dniElegido = null;
        Actualizar();
    });
}
