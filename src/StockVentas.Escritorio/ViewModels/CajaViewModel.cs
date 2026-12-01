using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Caja del empleado: abrirla con un monto inicial, ver su saldo y cerrarla con el efectivo contado.</summary>
public partial class CajaViewModel : ViewModelBase
{
    [ObservableProperty] private bool _tieneCaja;
    [ObservableProperty] private string _titulo = string.Empty;
    [ObservableProperty] private string _montoInicialTexto = "0";
    [ObservableProperty] private string _efectivoContadoTexto = string.Empty;
    [ObservableProperty] private string? _resultadoCierre;

    public ObservableCollection<LineaSaldo> Lineas { get; } = new();

    public CajaViewModel(ContextoApp contexto) : base(contexto)
    {
        Actualizar();
    }

    [RelayCommand]
    private void Actualizar()
    {
        var usuario = Contexto.Sesion.Usuario!;
        var caja = Contexto.Servicios.Comercio.CajaAbiertaDe(usuario.Dni);
        TieneCaja = caja != null;
        Lineas.Clear();

        if (caja == null)
        {
            Titulo = "No tenés una caja abierta.";
            return;
        }

        // calcularSaldo() del diagrama: la propia caja sabe sumar lo que se cobró en ella.
        var saldo = caja.CalcularSaldo();
        Titulo = TituloCajaAbierta(usuario, caja);
        Lineas.Add(new LineaSaldo("Monto inicial", Formato.Moneda(saldo.MontoInicial)));
        Lineas.Add(new LineaSaldo("Ventas en efectivo", Formato.Moneda(saldo.VentasEfectivo)));
        Lineas.Add(new LineaSaldo("Pagos de deuda cobrados", Formato.Moneda(saldo.PagosDeuda)));
        Lineas.Add(new LineaSaldo("Salidas de dinero", "− " + Formato.Moneda(saldo.SalidasDinero)));
        Lineas.Add(new LineaSaldo("Efectivo que debería haber", Formato.Moneda(saldo.SaldoEfectivo)));
        Lineas.Add(new LineaSaldo("Ventas con débito", Formato.Moneda(saldo.VentasDebito)));
        Lineas.Add(new LineaSaldo("Ventas con tarjeta de crédito", Formato.Moneda(saldo.VentasTarjeta)));
        Lineas.Add(new LineaSaldo("Ventas por transferencia", Formato.Moneda(saldo.VentasTransferencia)));
        Lineas.Add(new LineaSaldo("Ventas con QR", Formato.Moneda(saldo.VentasQR)));
        Lineas.Add(new LineaSaldo("Ventas a cuenta corriente", Formato.Moneda(saldo.VentasCuentaCorriente)));
        Lineas.Add(new LineaSaldo("Total vendido", Formato.Moneda(saldo.TotalVendido)));
    }

    /// <summary>«Caja [nombre del empleado] abierta el [fecha] - [hora]».</summary>
    public static string TituloCajaAbierta(Empleado empleado, Caja caja) =>
        $"Caja {empleado.NombreCompleto} abierta el {Formato.Dia(caja.FechaApertura)} - {caja.FechaApertura:HH:mm}";

    [RelayCommand]
    private async Task AbrirAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = null;
        ResultadoCierre = null;
        if (!Entradas.TryMonto(MontoInicialTexto, out var monto))
        {
            MensajeError = "Escribí el monto inicial con números (por ejemplo 5000 o 5.000,50). Si no hay, escribí 0.";
            return;
        }

        var usuario = Contexto.Sesion.Usuario!;
        Contexto.Servicios.Ejecutar(c => c.AbrirCaja(usuario, monto));
        Actualizar();
        await Task.CompletedTask;
    });

    [RelayCommand]
    private async Task CerrarAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = null;
        var usuario = Contexto.Sesion.Usuario!;

        // Regla de la Etapa 3: no se cierra la propia caja con una venta sin confirmar.
        if (Contexto.Sesion.TieneCarritoConProductos)
        {
            await Contexto.Dialogos.Error("Hay una venta sin confirmar",
                "Todavía tenés productos en la venta que estás armando. Confirmala o vaciala desde «Ventas» antes de cerrar la caja.");
            return;
        }

        if (!Entradas.TryMonto(EfectivoContadoTexto, out var contado))
        {
            MensajeError = "Contá el efectivo que hay en la caja y escribilo con números (por ejemplo 12500).";
            return;
        }

        var caja = Contexto.Servicios.Comercio.CajaAbiertaDe(usuario.Dni);
        if (caja == null) { Actualizar(); return; }
        var esperado = caja.CalcularSaldo().SaldoEfectivo;

        var confirmado = await Contexto.Dialogos.Confirmar("Cerrar la caja",
            $"Vas a cerrar la caja con {Formato.Moneda(contado)} contados.\nEfectivo que debería haber: {Formato.Moneda(esperado)}.\n¿Cerrar la caja?",
            "Sí, cerrar", "No");
        if (!confirmado) return;

        var cerrada = Contexto.Servicios.Ejecutar(c => c.CerrarCaja(usuario, contado));
        Contexto.Sesion.Carrito = null;

        var diferencia = cerrada.Diferencia ?? 0;
        ResultadoCierre = diferencia == 0
            ? "Caja cerrada. El efectivo coincide: no hay diferencia."
            : diferencia > 0
                ? $"Caja cerrada. Sobran {Formato.Moneda(diferencia)}."
                : $"Caja cerrada. Faltan {Formato.Moneda(-diferencia)}.";
        EfectivoContadoTexto = string.Empty;
        MontoInicialTexto = "0";
        Actualizar();
    });
}
