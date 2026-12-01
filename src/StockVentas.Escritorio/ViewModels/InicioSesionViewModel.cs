using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>«Inicio de Sesión»: primero se elige el perfil (Administrador o Empleado).</summary>
public partial class InicioSesionViewModel : ViewModelBase
{
    public InicioSesionViewModel(ContextoApp contexto) : base(contexto) { }

    [RelayCommand]
    private void Administrador() => Contexto.Navegador.IrAIngresoAdministrador();

    [RelayCommand]
    private void Empleado() => Contexto.Navegador.IrAIngresoEmpleado();
}
