using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Inicio de Sesión → Administrador: solo se pide la contraseña del administrador.</summary>
public partial class IngresoAdministradorViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _contrasena = string.Empty;

    public IngresoAdministradorViewModel(ContextoApp contexto) : base(contexto) { }

    [RelayCommand]
    private void Entrar()
    {
        MensajeError = null;
        try
        {
            var administrador = Contexto.Servicios.Comercio.IniciarSesionAdministrador(Contrasena);
            Contrasena = string.Empty;
            Contexto.Navegador.IniciarSesion(administrador);
        }
        catch (ReglaNegocioException ex)
        {
            Contexto.Servicios.GuardarSinAvisar(); // por si quedó anotado el aviso de intentos excedidos
            Contrasena = string.Empty;
            MensajeError = ex.Message;
        }
    }

    [RelayCommand]
    private void OlvideMiContrasena() => Contexto.Navegador.IrARecuperar();

    [RelayCommand]
    private void Atras() => Contexto.Navegador.IrALogin();
}
