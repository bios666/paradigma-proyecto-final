namespace StockVentas.Core.Modelos;

/// <summary>
/// Caja entendida como turno: se abre con un monto inicial y se cierra con el efectivo contado.
/// COMPOSICIÓN (como en el diagrama): las ventas y los cobros de deuda son parte de la caja;
/// la caja los guarda y solo deja leerlos. Por eso puede calcular su propio saldo.
/// </summary>
public class Caja : IMostrable
{
    [JsonInclude] public int Numero { get; private set; }
    [JsonInclude] public int DniEmpleado { get; private set; }

    /// <summary>Quién la abrió: el propio empleado (en datos de versiones anteriores, a veces el administrador).</summary>
    [JsonInclude] public int DniAbrio { get; private set; }

    [JsonInclude] public DateTime FechaApertura { get; private set; }
    [JsonInclude] public decimal MontoInicial { get; private set; }

    [JsonInclude] public DateTime? FechaCierre { get; private set; }
    [JsonInclude] public int? DniCerro { get; private set; }
    [JsonInclude] public decimal? EfectivoContado { get; private set; }
    [JsonInclude] public decimal? SaldoEsperado { get; private set; }
    [JsonInclude] public decimal? Diferencia { get; private set; }

    /// <summary>Motivo de la última corrección del administrador (cada corrección reemplaza el anterior).</summary>
    [JsonInclude] public string? MotivoCorreccion { get; private set; }
    [JsonInclude] public DateTime? FechaCorreccion { get; private set; }

    /// <summary>
    /// Montos que había antes de la última corrección, para mostrar qué se corrigió («$ 14.000,00 → $ 14.298,00»).
    /// Las cajas corregidas con versiones anteriores no los tienen.
    /// </summary>
    [JsonInclude] public decimal? MontoInicialAntesCorreccion { get; private set; }
    [JsonInclude] public decimal? EfectivoContadoAntesCorreccion { get; private set; }

    [JsonInclude, JsonPropertyName("Ventas")]
    private List<Venta> _ventas = new();

    [JsonInclude, JsonPropertyName("Cobros")]
    private List<CobroCuenta> _cobros = new();

    /// <summary>Retiros de efectivo de la caja física, con su motivo (las cajas viejas no tienen ninguno).</summary>
    [JsonInclude, JsonPropertyName("Salidas")]
    private List<SalidaCaja> _salidas = new();

    [JsonConstructor]
    private Caja() { }

    /// <summary>abrir(montoInicial) del diagrama: la caja nace abierta.</summary>
    internal Caja(int numero, int dniEmpleado, int dniAbrio, DateTime fechaApertura, decimal montoInicial)
    {
        Validador.MontoNoNegativo(montoInicial, "El monto inicial");
        Numero = numero;
        DniEmpleado = dniEmpleado;
        DniAbrio = dniAbrio;
        FechaApertura = fechaApertura;
        MontoInicial = montoInicial;
    }

    public bool EstaAbierta => FechaCierre == null;
    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<Venta> Ventas => _ventas;
    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<CobroCuenta> Cobros => _cobros;
    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<SalidaCaja> Salidas => _salidas;

    /// <summary>registrarVenta() del diagrama.</summary>
    internal void RegistrarVenta(Venta venta)
    {
        ExigirAbierta();
        _ventas.Add(venta);
    }

    /// <summary>Un pago de cuenta corriente entra como efectivo en la caja.</summary>
    internal void RegistrarCobro(DateTime fecha, decimal monto, int dniCliente)
    {
        ExigirAbierta();
        _cobros.Add(new CobroCuenta(fecha, monto, dniCliente));
    }

    /// <summary>
    /// Salida de dinero: el empleado retira efectivo de la caja física (monto y motivo). Se descuenta del efectivo
    /// que debería haber, así que no se puede retirar más de lo que hay.
    /// </summary>
    internal SalidaCaja RegistrarSalida(DateTime fecha, decimal monto, string? motivo, int dniEmpleado)
    {
        ExigirAbierta();
        Validador.MontoPositivo(monto, "El monto");
        var motivoLimpio = Validador.TextoObligatorio(motivo, "El motivo");
        var disponible = CalcularSaldo().SaldoEfectivo;
        if (monto > disponible)
            throw new ReglaNegocioException(
                $"En la caja debería haber {Formato.Moneda(disponible)} en efectivo: no se puede retirar {Formato.Moneda(monto)}.");

        var salida = new SalidaCaja(fecha, monto, motivoLimpio, dniEmpleado);
        _salidas.Add(salida);
        return salida;
    }

    /// <summary>
    /// calcularSaldo() del diagrama. Suma lo que ocurrió dentro del período (sin período: todo).
    /// Una venta cancelada en el período resta su total.
    /// </summary>
    public SaldoCaja CalcularSaldo(DateTime? desde = null, DateTime? hasta = null)
    {
        bool EnPeriodo(DateTime fecha) => (desde == null || fecha >= desde) && (hasta == null || fecha <= hasta);

        decimal efectivo = 0, tarjeta = 0, transferencia = 0, cuentaCorriente = 0, debito = 0, qr = 0;
        foreach (var venta in _ventas)
        {
            decimal neto = 0;
            if (EnPeriodo(venta.FechaVenta)) neto += venta.Total;
            if (venta.Cancelacion != null && EnPeriodo(venta.Cancelacion.Fecha)) neto -= venta.Total;

            switch (venta.MedioPago)
            {
                case MedioPago.Efectivo: efectivo += neto; break;
                case MedioPago.Tarjeta: tarjeta += neto; break;
                case MedioPago.Transferencia: transferencia += neto; break;
                case MedioPago.CuentaCorriente: cuentaCorriente += neto; break;
                case MedioPago.Debito: debito += neto; break;
                case MedioPago.QR: qr += neto; break;
            }
        }

        var pagos = _cobros.Where(c => EnPeriodo(c.Fecha)).Sum(c => c.Monto);
        var salidas = _salidas.Where(s => EnPeriodo(s.Fecha)).Sum(s => s.Monto);
        var inicial = EnPeriodo(FechaApertura) ? MontoInicial : 0;
        return new SaldoCaja(inicial, efectivo, tarjeta, transferencia, cuentaCorriente, pagos, debito, qr, salidas);
    }

    public string MostrarInfo() =>
        $"Caja N° {Numero} - abierta el {Formato.Fecha(FechaApertura)}" +
        (EstaAbierta ? " (abierta)" : $" - cerrada el {Formato.Fecha(FechaCierre!.Value)}, diferencia {Formato.Moneda(Diferencia ?? 0)}");

    internal void Cerrar(DateTime fecha, int dniCerro, decimal efectivoContado)
    {
        ExigirAbierta();
        Validador.MontoNoNegativo(efectivoContado, "El efectivo contado");

        var esperado = CalcularSaldo().SaldoEfectivo;
        FechaCierre = fecha;
        DniCerro = dniCerro;
        EfectivoContado = efectivoContado;
        SaldoEsperado = esperado;
        Diferencia = efectivoContado - esperado;
    }

    /// <summary>modificarCaja() del diagrama (la corrección la autoriza el Comercio).</summary>
    internal void Modificar(decimal nuevoMontoInicial, decimal? nuevoEfectivoContado, string motivo, DateTime fecha)
    {
        Validador.MontoNoNegativo(nuevoMontoInicial, "El monto inicial");
        if (nuevoEfectivoContado.HasValue)
        {
            if (EstaAbierta)
                throw new ReglaNegocioException("El efectivo contado solo se corrige en una caja ya cerrada.");
            Validador.MontoNoNegativo(nuevoEfectivoContado.Value, "El efectivo contado");
        }

        MontoInicialAntesCorreccion = MontoInicial;
        EfectivoContadoAntesCorreccion = EfectivoContado;
        MontoInicial = nuevoMontoInicial;
        MotivoCorreccion = motivo;
        FechaCorreccion = fecha;
        if (!EstaAbierta)
        {
            if (nuevoEfectivoContado.HasValue) EfectivoContado = nuevoEfectivoContado;
            SaldoEsperado = CalcularSaldo().SaldoEfectivo;
            Diferencia = (EfectivoContado ?? 0) - SaldoEsperado;
        }
    }

    private void ExigirAbierta()
    {
        if (!EstaAbierta) throw new ReglaNegocioException("La caja ya está cerrada.");
    }
}

/// <summary>Pago de cuenta corriente cobrado en una caja (parte de la Caja).</summary>
public class CobroCuenta
{
    [JsonInclude] public DateTime Fecha { get; private set; }
    [JsonInclude] public decimal Monto { get; private set; }
    [JsonInclude] public int DniCliente { get; private set; }

    [JsonConstructor]
    private CobroCuenta() { }

    internal CobroCuenta(DateTime fecha, decimal monto, int dniCliente)
    {
        Fecha = fecha;
        Monto = monto;
        DniCliente = dniCliente;
    }
}

/// <summary>Retiro de efectivo de la caja física, con su motivo (parte de la Caja).</summary>
public class SalidaCaja
{
    [JsonInclude] public DateTime Fecha { get; private set; }
    [JsonInclude] public decimal Monto { get; private set; }
    [JsonInclude] public string Motivo { get; private set; } = string.Empty;
    [JsonInclude] public int DniEmpleado { get; private set; }

    [JsonConstructor]
    private SalidaCaja() { }

    internal SalidaCaja(DateTime fecha, decimal monto, string motivo, int dniEmpleado)
    {
        Fecha = fecha;
        Monto = monto;
        Motivo = motivo;
        DniEmpleado = dniEmpleado;
    }
}
