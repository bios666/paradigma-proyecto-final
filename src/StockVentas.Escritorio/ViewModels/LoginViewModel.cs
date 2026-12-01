using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Inicio de Sesión → Empleado: usuario y contraseña.</summary>
public partial class LoginViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _usuario = string.Empty;

    [ObservableProperty]
    private string _contrasena = string.Empty;

    public LoginViewModel(ContextoApp contexto) : base(contexto) { }

    [RelayCommand]
    private void Entrar()
    {
        MensajeError = null;
        try
        {
            var empleado = Contexto.Servicios.Comercio.IniciarSesion(Usuario, Contrasena);
            Contrasena = string.Empty;
            Contexto.Navegador.IniciarSesion(empleado);
        }
        catch (ReglaNegocioException ex)
        {
            Contrasena = string.Empty;
            MensajeError = ex.Message;
        }
    }

    [RelayCommand]
    private void Atras() => Contexto.Navegador.IrALogin();
}
