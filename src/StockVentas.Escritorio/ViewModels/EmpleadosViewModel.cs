using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Empleados (administrador): crear, editar (datos, horas, sueldo, contraseña) y dar de baja.</summary>
public partial class EmpleadosViewModel : ViewModelBase
{
    public ObservableCollection<FilaEmpleado> Filas { get; } = new();

    [ObservableProperty] private bool _hayEmpleados;
    [ObservableProperty] private string _nombre = string.Empty;
    [ObservableProperty] private string _apellido = string.Empty;
    [ObservableProperty] private string _dni = string.Empty;
    [ObservableProperty] private string _usuario = string.Empty;
    [ObservableProperty] private string _contrasena = string.Empty;
    [ObservableProperty] private string? _mensajeOk;

    // Edición de un empleado
    private int? _dniEditando;
    [ObservableProperty] private bool _editando;
    [ObservableProperty] private string _tituloEdicion = string.Empty;
    [ObservableProperty] private string _editarNombre = string.Empty;
    [ObservableProperty] private string _editarApellido = string.Empty;
    [ObservableProperty] private string _editarUsuario = string.Empty;
    [ObservableProperty] private string _editarHorasTexto = string.Empty;
    [ObservableProperty] private string _editarSueldoTexto = string.Empty;
    [ObservableProperty] private string _editarContrasena = string.Empty;
    [ObservableProperty] private string? _errorEdicion;

    public EmpleadosViewModel(ContextoApp contexto) : base(contexto)
    {
        Actualizar();
    }

    private void Actualizar()
    {
        var comercio = Contexto.Servicios.Comercio;
        Filas.Clear();
        foreach (var empleado in comercio.EmpleadosActivos)
            Filas.Add(new FilaEmpleado(empleado, comercio.CajaAbiertaDe(empleado.Dni) != null, DarDeBajaEmpleado, Editar));
        HayEmpleados = Filas.Count > 0;
    }

    [RelayCommand]
    private async Task CrearAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = null;
        MensajeOk = null;
        if (!Entradas.TryEntero(Dni.Replace(".", string.Empty), out var dni))
        {
            MensajeError = "El DNI debe tener solo números.";
            return;
        }

        var admin = Contexto.Sesion.Usuario;
        var datos = new DatosEmpleado(Nombre, Apellido, dni, Usuario, Contrasena);
        var creado = Contexto.Servicios.Ejecutar(c => c.AnadirEmpleado(admin, datos));

        MensajeOk = $"Se creó el empleado {creado.NombreCompleto}. Ya puede entrar con el usuario «{creado.Usuario}».";
        Nombre = Apellido = Dni = Usuario = Contrasena = string.Empty;
        Actualizar();
        await Task.CompletedTask;
    });

    private Task Editar(FilaEmpleado fila)
    {
        MensajeOk = null;
        ErrorEdicion = null;
        var empleado = Contexto.Servicios.Comercio.BuscarEmpleado(fila.Dni);
        if (empleado == null) { Actualizar(); return Task.CompletedTask; }

        _dniEditando = empleado.Dni;
        TituloEdicion = $"Editar a {empleado.NombreCompleto} (DNI {empleado.Dni})";
        EditarNombre = empleado.Nombre;
        EditarApellido = empleado.Apellido;
        EditarUsuario = empleado.Usuario;
        EditarHorasTexto = Formato.NumeroEditable(empleado.HorasTrabajadas);
        EditarSueldoTexto = Formato.NumeroEditable(empleado.Sueldo);
        EditarContrasena = string.Empty;
        Editando = true;
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void CancelarEdicion()
    {
        Editando = false;
        _dniEditando = null;
        ErrorEdicion = null;
        EditarContrasena = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarCambiosAsync() => await EjecutarAsync(async () =>
    {
        ErrorEdicion = null;
        MensajeOk = null;
        if (_dniEditando is not { } dni) return;
        if (!Entradas.TryMonto(EditarHorasTexto, out var horas))
        {
            ErrorEdicion = "Escribí las horas trabajadas con números (por ejemplo 40 o 37,5). Si no hay, escribí 0.";
            return;
        }
        if (!Entradas.TryMonto(EditarSueldoTexto, out var sueldo))
        {
            ErrorEdicion = "Escribí el último sueldo con números (por ejemplo 450000). Si no hay, escribí 0.";
            return;
        }

        var admin = Contexto.Sesion.Usuario;
        var cambios = new CambiosEmpleado(EditarNombre, EditarApellido, EditarUsuario, horas, sueldo,
            string.IsNullOrEmpty(EditarContrasena) ? null : EditarContrasena);
        var empleado = Contexto.Servicios.Ejecutar(c => c.ModificarEmpleado(admin, dni, cambios));

        MensajeOk = $"Se guardaron los cambios de {empleado.NombreCompleto}." +
                    (cambios.ContrasenaNueva != null ? $" Ahora entra con el usuario «{empleado.Usuario}» y la contraseña nueva." : "");
        CancelarEdicion();
        Actualizar();
        await Task.CompletedTask;
    });

    private async Task DarDeBajaEmpleado(FilaEmpleado fila) => await EjecutarAsync(async () =>
    {
        MensajeOk = null;
        var confirmado = await Contexto.Dialogos.Confirmar("Dar de baja",
            $"¿Querés dar de baja a {fila.Nombre}? Ya no va a poder entrar al sistema. Sus ventas anteriores se conservan.",
            "Sí, dar de baja", "No", peligro: true);
        if (!confirmado) return;

        var admin = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c => c.BorrarEmpleado(admin, fila.Dni));
        Actualizar();
    });
}
