using Avalonia.Controls;
using Avalonia.Threading;
using StockVentas.Escritorio.ViewModels;

namespace StockVentas.Escritorio.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Si la persona cierra la ventana con la caja abierta, no se cierra: se muestra el error y se la lleva
    /// a su caja. Solo se frena el cierre hecho por la persona; si se apaga la computadora, se deja cerrar.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!e.IsProgrammatic && e.CloseReason == WindowCloseReason.WindowClosing &&
            DataContext is MainWindowViewModel { PuedeSalir: false } modelo)
        {
            e.Cancel = true;
            Dispatcher.UIThread.Post(() => _ = modelo.AvisarCajaAbiertaAsync());
        }
        base.OnClosing(e);
    }
}
