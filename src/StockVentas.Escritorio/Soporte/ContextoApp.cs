namespace StockVentas.Escritorio.Soporte;

public interface INavegador
{
    void IrAPrimerInicio();
    /// <summary>«Inicio de Sesión»: elegir Administrador o Empleado.</summary>
    void IrALogin();
    void IrAIngresoEmpleado();
    void IrARecuperar();
    void IrAIngresoAdministrador();
    void IniciarSesion(Empleado usuario);
    void CerrarSesion();
}

/// <summary>Lo que necesitan todas las pantallas: servicios, diálogos, sesión y navegación.</summary>
public sealed class ContextoApp
{
    public Contenedor Servicios { get; }
    public IDialogos Dialogos { get; }
    public Sesion Sesion { get; }
    public INavegador Navegador { get; set; } = null!;

    /// <summary>Cambia a otra pantalla del menú lateral por su título (por ejemplo «Caja»). Lo completa el marco principal.</summary>
    public Action<string>? IrAMenu { get; set; }

    /// <summary>Botón «Administrador» del menú del empleado: abre la segunda ventana, la del administrador.</summary>
    public Action? AbrirAdministracion { get; set; }

    /// <summary>
    /// Es la segunda ventana (la del administrador, abierta desde la sesión de un empleado). Ahí no se restauran copias
    /// de seguridad, porque reemplazarían los datos mientras el empleado sigue trabajando en la otra ventana.
    /// </summary>
    public bool EsVentanaAdministracion { get; init; }

    public ContextoApp(Contenedor servicios, IDialogos dialogos, Sesion sesion)
    {
        Servicios = servicios;
        Dialogos = dialogos;
        Sesion = sesion;
    }
}
