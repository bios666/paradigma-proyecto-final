using Avalonia.Controls;
using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.Views;

public partial class EmpleadosView : UserControl
{
    public EmpleadosView()
    {
        InitializeComponent();
        Desplazamiento.SubirAlActivar(this, Desplazador, "Editando");
    }
}
