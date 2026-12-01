namespace StockVentas.Escritorio.ViewModels;

/// <summary>Un botón del menú lateral y la pantalla que abre.</summary>
public partial class ItemMenu : ObservableObject
{
    private readonly Func<ViewModelBase> _crearPantalla;
    private readonly Action<ItemMenu> _alElegir;

    public string Titulo { get; }

    [ObservableProperty]
    private bool _esActivo;

    public ItemMenu(string titulo, Func<ViewModelBase> crearPantalla, Action<ItemMenu> alElegir)
    {
        Titulo = titulo;
        _crearPantalla = crearPantalla;
        _alElegir = alElegir;
    }

    public ViewModelBase CrearPantalla() => _crearPantalla();

    [RelayCommand]
    private void Elegir() => _alElegir(this);
}
