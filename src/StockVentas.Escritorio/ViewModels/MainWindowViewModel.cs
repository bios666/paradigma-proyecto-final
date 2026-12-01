using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

public partial class MainWindowViewModel : ViewModelBase, INavegador
{
    [ObservableProperty]
    private ViewModelBase? _actual;

    /// <summary>Antes de iniciar sesión se muestra el fondo azul oscuro de las pantallas de ingreso.</summary>
    [ObservableProperty]
    private bool _mostrarFondoIngreso = true;

    partial void OnActualChanged(ViewModelBase? value) => MostrarFondoIngreso = value is not ShellViewModel;

    /// <summary>
    /// Segunda ventana, solo para el administrador: empieza en «Inicio de Sesión → Administrador» y, al cerrar la
    /// sesión (o al tocar «Atrás»), se cierra la ventana en lugar de volver al inicio de sesión general.
    /// </summary>
    public bool SoloAdministracion { get; }

    /// <summary>Cierra la ventana (lo completa quien la abre).</summary>
    public Action? CerrarVentana { get; set; }

    public MainWindowViewModel(ContextoApp contexto, bool soloAdministracion = false) : base(contexto)
    {
        SoloAdministracion = soloAdministracion;
        contexto.Navegador = this;
    }

    /// <summary>Primera pantalla: crear el administrador si no existe, o iniciar sesión.</summary>
    public void Iniciar()
    {
        if (SoloAdministracion)
            IrAIngresoAdministrador();
        else if (!Contexto.Servicios.Comercio.ExisteAdministrador)
            IrAPrimerInicio();
        else
            IrALogin();
    }

    public void IrAPrimerInicio() => Actual = new PrimerInicioViewModel(Contexto);

    public void IrALogin()
    {
        if (SoloAdministracion) CerrarVentana?.Invoke(); // «Atrás» en la ventana del administrador: se cierra
        else Actual = new InicioSesionViewModel(Contexto);
    }

    public void IrAIngresoEmpleado() => Actual = new LoginViewModel(Contexto);
    public void IrARecuperar() => Actual = new RecuperarViewModel(Contexto);
    public void IrAIngresoAdministrador() => Actual = new IngresoAdministradorViewModel(Contexto);

    public void IniciarSesion(Empleado usuario)
    {
        Contexto.Sesion.Iniciar(usuario);
        Actual = new ShellViewModel(Contexto);
    }

    /// <summary>¿Se puede salir del programa? No, si el usuario tiene su caja abierta.</summary>
    public bool PuedeSalir => !Contexto.Sesion.TieneCajaAbierta;

    public async Task AvisarCajaAbiertaAsync()
    {
        if (Actual is ShellViewModel shell) await shell.AvisarCajaAbiertaAsync();
    }

    public void CerrarSesion()
    {
        Contexto.Sesion.Cerrar();
        IrALogin();
    }
}
