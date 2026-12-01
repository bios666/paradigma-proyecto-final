using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Primer inicio: se define una única vez la contraseña del administrador y se entregan sus contraseñas de respaldo.</summary>
public partial class PrimerInicioViewModel : ViewModelBase
{

    [ObservableProperty] private string _contrasena = string.Empty;

    [ObservableProperty] private bool _mostrandoCredenciales;
    [ObservableProperty] private string? _archivoGuardado;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinuarCommand))]
    private bool _confirmoGuardado;

    public ObservableCollection<string> Codigos { get; } = new();

    public PrimerInicioViewModel(ContextoApp contexto) : base(contexto) { }

    [RelayCommand]
    private async Task CrearCuentaAsync()
    {
        MensajeError = null;
        Ocupado = true;
        try
        {
            var contrasena = Contrasena;
            var credenciales = await Task.Run(() =>
                Contexto.Servicios.Ejecutar(c => c.CrearAdministrador(contrasena)));

            Codigos.Clear();
            foreach (var codigo in credenciales.CodigosRespaldo) Codigos.Add(codigo);
            MostrandoCredenciales = true;
            GuardarEnEscritorio(credenciales);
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

    /// <summary>El archivo se guarda solo en el Escritorio; si ya existía, se reemplaza.</summary>
    private void GuardarEnEscritorio(CredencialesGeneradas credenciales)
    {
        try
        {
            var ruta = CredencialesEnEscritorio.Guardar(credenciales, Contexto.Servicios.Reloj.Ahora);
            ArchivoGuardado = $"Archivo guardado en: {ruta}";
            ConfirmoGuardado = true;
        }
        catch (ReglaNegocioException ex)
        {
            MensajeError = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeContinuar))]
    private void Continuar() => Contexto.Navegador.IrALogin();

    private bool PuedeContinuar() => ConfirmoGuardado;
}
