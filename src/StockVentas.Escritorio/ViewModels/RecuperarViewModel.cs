using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>
/// Inicio de Sesión → Administrador → Recuperación. Paso 1: la clave de recuperación (una contraseña de respaldo
/// de credenciales.txt). Paso 2: como se olvidó la contraseña, se elige una nueva y se entra a la administración.
/// </summary>
public partial class RecuperarViewModel : ViewModelBase
{
    [ObservableProperty] private string _codigo = string.Empty;
    [ObservableProperty] private string _nuevaContrasena = string.Empty;
    [ObservableProperty] private string _repetirContrasena = string.Empty;

    /// <summary>La clave de recuperación fue aceptada: se muestra el paso de la contraseña nueva.</summary>
    [ObservableProperty] private bool _codigoAceptado;

    public RecuperarViewModel(ContextoApp contexto) : base(contexto) { }

    [RelayCommand]
    private void Entrar()
    {
        MensajeError = null;
        try
        {
            Contexto.Servicios.Comercio.VerificarCodigoRecuperacion(Codigo);
            CodigoAceptado = true;
        }
        catch (ReglaNegocioException ex)
        {
            Contexto.Servicios.GuardarSinAvisar(); // por si quedó anotado el aviso de intentos excedidos
            MensajeError = ex.Message;
        }
    }

    [RelayCommand]
    private async Task GuardarYEntrarAsync()
    {
        MensajeError = null;
        if (NuevaContrasena != RepetirContrasena)
        {
            MensajeError = "Las contraseñas nuevas no coinciden. Escribilas de nuevo.";
            return;
        }

        Ocupado = true;
        Administrador administrador;
        try
        {
            var codigo = Codigo;
            var nueva = NuevaContrasena;
            administrador = await Task.Run(() => Contexto.Servicios.Ejecutar(c => c.RecuperarAdministrador(codigo, nueva)));
        }
        catch (ReglaNegocioException ex)
        {
            Contexto.Servicios.GuardarSinAvisar();
            MensajeError = ex.Message;
            return;
        }
        catch (AlmacenamientoException ex)
        {
            Registro.Error(ex);
            MensajeError = ex.Message;
            return;
        }
        finally
        {
            Ocupado = false;
        }

        NuevaContrasena = RepetirContrasena = Codigo = string.Empty;
        await Contexto.Dialogos.Informar("Contraseña nueva guardada",
            "Desde ahora entrá a la administración con tu contraseña nueva. Las claves de recuperación de credenciales.txt siguen sirviendo.");
        Contexto.Navegador.IniciarSesion(administrador);
    }

    [RelayCommand]
    private void Atras() => Contexto.Navegador.IrAIngresoAdministrador();
}
