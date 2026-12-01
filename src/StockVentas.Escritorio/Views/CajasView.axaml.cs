using Avalonia.Controls;
using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.Views;

public partial class CajasView : UserControl
{
    public CajasView()
    {
        InitializeComponent();
        Desplazamiento.SubirAlActivar(this, Desplazador, "Corrigiendo");
    }
}
