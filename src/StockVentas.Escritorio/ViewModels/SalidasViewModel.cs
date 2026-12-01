using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Salidas (empleado): registrar que se retira efectivo de la caja física, con el monto y el motivo. Se descuenta del
/// efectivo que debería haber en la caja y el administrador lo ve después en el historial de cajas.
/// </summary>
public partial class SalidasViewModel : ViewModelBase
{
    public ObservableCollection<FilaSalida> Salidas { get; } = new();

    [ObservableProperty] private bool _hayCaja;
    [ObservableProperty] private bool _haySalidas;
    [ObservableProperty] private string _montoTexto = string.Empty;
    [ObservableProperty] private string _motivo = string.Empty;
    [ObservableProperty] private string? _mensajeOk;
    [ObservableProperty] private string _efectivoTexto = string.Empty;
    [ObservableProperty] private string _totalTexto = string.Empty;

    public SalidasViewModel(ContextoApp contexto) : base(contexto)
    {
        Actualizar();
    }

    private void Actualizar()
    {
        var caja = Contexto.Servicios.Comercio.CajaAbiertaDe(Contexto.Sesion.Usuario!.Dni);
        HayCaja = caja != null;
        Salidas.Clear();
        if (caja == null) return;

        var saldo = caja.CalcularSaldo();
        EfectivoTexto = $"Efectivo que debería haber en la caja: {Formato.Moneda(saldo.SaldoEfectivo)}";
        foreach (var salida in caja.Salidas.OrderByDescending(s => s.Fecha))
            Salidas.Add(FilaSalida.De(salida));
        HaySalidas = Salidas.Count > 0;
        TotalTexto = $"Total retirado en esta caja: {Formato.Moneda(saldo.SalidasDinero)}";
    }

    [RelayCommand]
    private void IrACaja() => Contexto.IrAMenu?.Invoke(ShellViewModel.TituloCaja);

    [RelayCommand]
    private async Task RegistrarAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (!Entradas.TryMonto(MontoTexto, out var monto) || monto <= 0)
        {
            MensajeError = "Escribí el monto que sacás de la caja, con números y mayor a 0 (por ejemplo 2000).";
            return;
        }
        if (string.IsNullOrWhiteSpace(Motivo))
        {
            MensajeError = "Escribí el motivo de la salida (por ejemplo «Pago al proveedor de pan»).";
            return;
        }

        var motivo = Motivo.Trim();
        var confirmado = await Contexto.Dialogos.Confirmar("Registrar una salida de dinero",
            $"Vas a registrar que sacás {Formato.Moneda(monto)} en efectivo de la caja.\nMotivo: {motivo}\n\n" +
            "Se descuenta del efectivo que debería haber y el administrador lo va a ver. ¿Registrar?",
            "Sí, registrar", "No");
        if (!confirmado) return;

        var usuario = Contexto.Sesion.Usuario;
        var salida = Contexto.Servicios.Ejecutar(c => c.RegistrarSalida(usuario, monto, motivo));
        MensajeOk = $"Se registró la salida de {Formato.Moneda(salida.Monto)} ({salida.Motivo}).";
        MontoTexto = Motivo = string.Empty;
        Actualizar();
    });
}
