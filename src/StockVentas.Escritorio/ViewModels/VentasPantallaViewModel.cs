using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// «Ventas»: tres pestañas, Registrar Venta (el panel de venta), Historial de Ventas (las propias, con su ticket)
/// y Cancelar Venta (las de la caja abierta, como devolución, fallido o vencido).
/// </summary>
public partial class VentasPantallaViewModel : ViewModelBase
{
    [ObservableProperty] private ViewModelBase _pestana;
    [ObservableProperty] private bool _enRegistrar = true;
    [ObservableProperty] private bool _enHistorial;
    [ObservableProperty] private bool _enCancelar;

    public VentasPantallaViewModel(ContextoApp contexto) : base(contexto)
    {
        _pestana = new NuevaVentaViewModel(contexto);
    }

    [RelayCommand]
    private void RegistrarVenta() => Mostrar(new NuevaVentaViewModel(Contexto), registrar: true);

    [RelayCommand]
    private void HistorialDeVentas() => Mostrar(new VentasViewModel(Contexto, ModoVentas.Historial), historial: true);

    [RelayCommand]
    private void CancelarVenta() => Mostrar(new VentasViewModel(Contexto, ModoVentas.Cancelar), cancelar: true);

    private void Mostrar(ViewModelBase pestana, bool registrar = false, bool historial = false, bool cancelar = false)
    {
        Pestana = pestana; // el carrito vive en la sesión: no se pierde al cambiar de pestaña
        EnRegistrar = registrar;
        EnHistorial = historial;
        EnCancelar = cancelar;
    }
}
