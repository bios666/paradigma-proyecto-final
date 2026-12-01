using Avalonia.Controls;
using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.Views;

public partial class VentasView : UserControl
{
    public VentasView()
    {
        InitializeComponent();
        Desplazamiento.SubirAlActivar(this, Desplazador, "Cancelando");
    }
}
