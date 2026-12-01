using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using StockVentas.Escritorio.ViewModels;

namespace StockVentas.Escritorio.Views;

public partial class NuevaVentaView : UserControl
{
    private NuevaVentaViewModel? _modelo;

    public NuevaVentaView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_modelo != null) _modelo.PropertyChanged -= AlCambiar;
            _modelo = DataContext as NuevaVentaViewModel;
            if (_modelo != null) _modelo.PropertyChanged += AlCambiar;
        };
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => CajaBusqueda.Focus());
    }

    /// <summary>Al abrir el panel del producto, el cursor va a «Cantidad»; al cerrarlo, vuelve a la búsqueda.</summary>
    private void AlCambiar(object? origen, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NuevaVentaViewModel.PanelAbierto) || _modelo == null) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (_modelo.PanelAbierto)
            {
                CajaCantidad.Focus();
                CajaCantidad.SelectAll();
            }
            else
            {
                CajaBusqueda.Focus();
            }
        });
    }
}
