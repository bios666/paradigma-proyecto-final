using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

public partial class MiCuentaViewModel : ViewModelBase
{

    public bool EsAdministrador { get; }

    // Cambio de contraseña
    [ObservableProperty] private string _contrasenaActual = string.Empty;
    [ObservableProperty] private string _contrasenaNueva = string.Empty;
    [ObservableProperty] private string _repetirNueva = string.Empty;
    [ObservableProperty] private string? _mensajeCambio;

    // Contraseñas de respaldo (solo administrador)
    [ObservableProperty] private string _contrasenaParaRespaldo = string.Empty;
    [ObservableProperty] private bool _hayCodigos;
    [ObservableProperty] private string? _archivoGuardado;
    [ObservableProperty] private string _codigosDisponibles = string.Empty;

    public ObservableCollection<string> Codigos { get; } = new();

    public MiCuentaViewModel(ContextoApp contexto) : base(contexto)
    {
        EsAdministrador = contexto.Sesion.EsAdministrador;
        ActualizarDisponibles();
    }

    [RelayCommand]
    private async Task CambiarContrasenaAsync()
    {
        MensajeError = null;
        MensajeCambio = null;
        if (ContrasenaNueva != RepetirNueva)
        {
            MensajeError = "Las contraseñas nuevas no coinciden. Escribilas de nuevo.";
            return;
        }

        Ocupado = true;
        var nueva = ContrasenaNueva;
        try
        {
            var (actual, usuario) = (ContrasenaActual, Contexto.Sesion.Usuario);
            await Task.Run(() => Contexto.Servicios.Ejecutar(c => c.CambiarContrasena(usuario, actual, nueva)));
        }
        catch (ReglaNegocioException ex)
        {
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

        ContrasenaActual = ContrasenaNueva = RepetirNueva = string.Empty;
        MensajeCambio = "Tu contraseña se cambió correctamente.";

        if (EsAdministrador)
        {
            var generar = await Contexto.Dialogos.Confirmar("Archivo de credenciales",
                "Como cambiaste la contraseña, el archivo con tus credenciales quedó desactualizado. ¿Querés generar contraseñas de respaldo nuevas y un archivo nuevo ahora?",
                "Sí, generar", "Más tarde");
            if (generar) await GenerarCodigosConAsync(nueva);
        }
    }

    [RelayCommand]
    private async Task GenerarCodigosAsync()
    {
        MensajeError = null;
        await GenerarCodigosConAsync(ContrasenaParaRespaldo);
        ContrasenaParaRespaldo = string.Empty;
    }

    private async Task GenerarCodigosConAsync(string contrasena)
    {
        Ocupado = true;
        try
        {
            var usuario = Contexto.Sesion.Usuario;
            var credenciales = await Task.Run(() =>
                Contexto.Servicios.Ejecutar(c => c.RegenerarCodigos(usuario, contrasena)));

            Codigos.Clear();
            foreach (var codigo in credenciales.CodigosRespaldo) Codigos.Add(codigo);
            HayCodigos = true;
            ArchivoGuardado = $"Archivo guardado en: {CredencialesEnEscritorio.Guardar(credenciales, Contexto.Servicios.Reloj.Ahora)}";
            ActualizarDisponibles();
        }
        catch (ReglaNegocioException ex)
        {
            MensajeError = ex.Message;
        }
        catch (AlmacenamientoException ex)
        {
            Registro.Error(ex);
            MensajeError = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    private void ActualizarDisponibles()
    {
        if (Contexto.Sesion.Usuario is Administrador admin)
            CodigosDisponibles = $"Contraseñas de respaldo disponibles: {admin.CodigosDisponibles}.";
    }
}
