using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Inicio del administrador: cajas abiertas de los empleados, clientes con deuda y poco stock.</summary>
public partial class InicioViewModel : ViewModelBase
{
    public string Saludo { get; }

    [ObservableProperty] private string _resumenCajas = string.Empty;
    [ObservableProperty] private string _textoStock = string.Empty;

    public ObservableCollection<string> PocoStock { get; } = new();

    public InicioViewModel(ContextoApp contexto) : base(contexto)
    {
        var usuario = contexto.Sesion.Usuario!;
        Saludo = $"Hola, {usuario.Nombre}";
        Actualizar();
    }

    [RelayCommand]
    private void Actualizar()
    {
        var comercio = Contexto.Servicios.Comercio;
        ResumenCajas =
            $"Cajas de empleados abiertas ahora: {comercio.CajasAbiertas.Count}. Clientes con deuda en cuenta corriente: {comercio.ClientesConDeuda.Count}.";

        PocoStock.Clear();
        foreach (var producto in comercio.ProductosConPocoStock)
            PocoStock.Add($"{producto.Descripcion}: quedan {Formato.Stock(producto.Cantidad, producto.UnidadMedida)}");
        TextoStock = PocoStock.Count == 0
            ? "Todo el stock está en orden."
            : "Estos productos tienen poco stock:";
    }
}
