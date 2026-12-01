using StockVentas.Escritorio.ViewModels;
using StockVentas.Escritorio.Views;

namespace StockVentas.Escritorio.Soporte;

/// <summary>
/// Segunda ventana para el administrador. Se abre con el botón «Administrador» del menú del empleado, sin cerrar la
/// sesión del empleado: tiene su propia sesión (pide la contraseña del administrador) y trabaja sobre el mismo
/// comercio. Hay una sola a la vez: si ya está abierta, se la trae al frente.
/// </summary>
public static class VentanaAdministracion
{
    private static MainWindow? _abierta;

    public static void Abrir(Contenedor contenedor)
    {
        if (_abierta != null)
        {
            _abierta.Activate();
            return;
        }

        var ventana = new MainWindow { Title = "Administración · Sistema de Gestión de Stock y Ventas" };
        var contexto = new ContextoApp(contenedor, new Dialogos(() => ventana), new Sesion(contenedor))
        {
            EsVentanaAdministracion = true
        };
        var modelo = new MainWindowViewModel(contexto, soloAdministracion: true) { CerrarVentana = ventana.Close };
        ventana.DataContext = modelo;
        ventana.Closed += (_, _) => _abierta = null;
        _abierta = ventana;
        modelo.Iniciar();
        ventana.Show();
    }
}
