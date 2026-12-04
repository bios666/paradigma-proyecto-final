namespace StockVentas.Core.Modelos;

public partial class Comercio
{
    private const string ClaveRecuperacion = "__recuperacion__";
    private const string ClaveAdministrador = "__administrador__";

    public const string AccionIntentoFallido = "Intento fallido de ingreso";
    public const string AccionIntentosExcedidos = "Límite de intentos excedido";
    public const string AccionVentaVencido = "Venta de producto vencido";

    public int IntentosPermitidos => ReglasSistema.IntentosMaximos;

    public IReadOnlyList<EntradaBitacora> Advertencias(Empleado? usuario)
    {
        ExigirAdministrador(usuario);
        return _bitacora.Where(b => b.Accion is AccionIntentoFallido or AccionIntentosExcedidos or AccionVentaVencido)
                        .Reverse().ToList();
    }

    public int ContarAdvertenciasNuevas(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var hoy = _reloj.Ahora;
        return Advertencias(admin).Count(e => !admin.VioEvento(e.Fecha)) +
               AvisosDeProductos(hoy).Count(clave => !admin.VioAviso(clave));
    }

    public void MarcarAdvertenciasVistas(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var hoy = _reloj.Ahora;
        admin.MarcarAdvertenciasVistas(hoy, AvisosDeProductos(hoy));
    }

    private IEnumerable<string> AvisosDeProductos(DateTime hoy) =>
        AvisosDeVencimiento.Select(p => p.ClaveAvisoVencimiento(hoy))
            .Concat(ProductosConPocoStock.Select(p => p.ClaveAvisoStock));

    private void AnotarIntentoFallido(string clave, string conQue)
    {
        var numero = RegistrarFallo(clave);
        Registrar(null, AccionIntentoFallido,
            $"Intento {numero} de {ReglasSistema.IntentosMaximos}: se escribió mal {conQue}.");
        if (numero >= ReglasSistema.IntentosMaximos)
            Registrar(null, AccionIntentosExcedidos,
                $"Se superó el límite de {ReglasSistema.IntentosMaximos} intentos con {conQue}. " +
                $"El ingreso a la administración quedó bloqueado {ReglasSistema.EsperaTrasBloqueo.TotalMinutes:0} minuto.");
    }

    private bool EstaBloqueado(string clave) =>
        _intentos.TryGetValue(clave, out var estado) && estado.BloqueadoHasta != null;

    private readonly Dictionary<string, (int Fallidos, DateTime? BloqueadoHasta)> _intentos = new();

    [JsonIgnore]
    public IReadOnlyList<Empleado> Empleados => _empleados;

    // POLIMORFISMO: se le pregunta EsAdministrador a cada Empleado; el Administrador responde distinto.
    public IReadOnlyList<Empleado> EmpleadosActivos =>
        _empleados.Where(e => e.Activo && !e.EsAdministrador).OrderBy(e => e.Apellido).ThenBy(e => e.Nombre).ToList();

    public bool ExisteAdministrador => _empleados.Any(e => e.EsAdministrador);

    public Empleado? BuscarEmpleado(int dni) => _empleados.FirstOrDefault(e => e.Dni == dni);

    public Cliente? BuscarCliente(int dni) => _clientes.FirstOrDefault(c => c.Activo && c.Dni == dni);

    public IReadOnlyList<Cliente> BuscarClientes(string? texto) =>
        Filtrar(_clientes.Where(c => c.Activo), texto).OrderBy(c => c.Apellido).ThenBy(c => c.Nombre).ToList();

    public IReadOnlyList<Cliente> ClientesConDeuda =>
        _clientes.Where(c => c.Activo && c.Deuda > 0).OrderByDescending(c => c.Deuda).ToList();

    public CredencialesGeneradas CrearAdministrador(string contrasena)
    {
        if (ExisteAdministrador)
            throw new ReglaNegocioException("La contraseña del administrador ya fue creada. Solo se define una vez.");

        var codigos = CodigosRespaldo.Generar(ReglasSistema.CantidadCodigosRespaldo);
        var administrador = new Administrador(contrasena, codigos, _hasher);

        _empleados.Add(administrador);
        Registrar(administrador, "Creación del administrador", "Se definió la contraseña del administrador.");
        return new CredencialesGeneradas(contrasena, codigos);
    }

    public Administrador IniciarSesionAdministrador(string? contrasena)
    {
        VerificarBloqueo(ClaveAdministrador);
        var administrador = _empleados.OfType<Administrador>().FirstOrDefault()
            ?? throw new ReglaNegocioException("Todavía no se creó la contraseña del administrador.");

        if (!administrador.VerificarContrasena(contrasena, _hasher))
        {
            AnotarIntentoFallido(ClaveAdministrador, "la contraseña del administrador");
            var bloqueado = EstaBloqueado(ClaveAdministrador);
            throw new ReglaNegocioException(bloqueado
                ? $"Hiciste demasiados intentos. Esperá {ReglasSistema.EsperaTrasBloqueo.TotalMinutes:0} minuto e intentá de nuevo."
                : "La contraseña del administrador no es correcta.");
        }

        _intentos.Remove(ClaveAdministrador);
        administrador.ActualizarContrasenaAnterior(contrasena!, _hasher);
        return administrador;
    }

    public CredencialesGeneradas RegenerarCodigos(Empleado? usuario, string contrasenaActual)
    {
        var administrador = ExigirAdministrador(usuario);
        if (!administrador.VerificarContrasena(contrasenaActual, _hasher))
            throw new ReglaNegocioException("La contraseña actual no es correcta.");

        var codigos = CodigosRespaldo.Generar(ReglasSistema.CantidadCodigosRespaldo);
        administrador.ReemplazarCodigos(codigos, _hasher);
        Registrar(administrador, "Códigos de respaldo regenerados", "Se generaron contraseñas de respaldo nuevas.");
        return new CredencialesGeneradas(contrasenaActual, codigos);
    }

    public void VerificarCodigoRecuperacion(string? codigoRespaldo)
    {
        VerificarBloqueo(ClaveRecuperacion);
        AdministradorConCodigo(codigoRespaldo);
    }

    public Administrador RecuperarAdministrador(string? codigoRespaldo, string? contrasenaNueva)
    {
        VerificarBloqueo(ClaveRecuperacion);
        Validador.Contrasena(contrasenaNueva);

        var administrador = AdministradorConCodigo(codigoRespaldo);
        administrador.CambiarContrasena(contrasenaNueva, _hasher);
        Registrar(administrador, "Acceso recuperado",
            "El administrador entró con una contraseña de respaldo.");
        return administrador;
    }

    private Administrador AdministradorConCodigo(string? codigoRespaldo)
    {
        var administrador = _empleados.OfType<Administrador>().FirstOrDefault()
            ?? throw new ReglaNegocioException("Todavía no hay un administrador creado.");

        if (!administrador.VerificarCodigo(codigoRespaldo, _hasher))
        {
            AnotarIntentoFallido(ClaveRecuperacion, "una contraseña de respaldo");
            var bloqueado = EstaBloqueado(ClaveRecuperacion);
            throw new ReglaNegocioException(bloqueado
                ? $"Hiciste demasiados intentos. Esperá {ReglasSistema.EsperaTrasBloqueo.TotalMinutes:0} minuto e intentá de nuevo."
                : "La clave de recuperación no es válida.");
        }

        _intentos.Remove(ClaveRecuperacion);
        return administrador;
    }

    public Empleado IniciarSesion(string? usuario, string? contrasena)
    {
        var clave = Cadenas.Normalizar(usuario);
        VerificarBloqueo(clave);

        var empleado = _empleados.FirstOrDefault(e => e.Activo && !e.EsAdministrador && e.SeLlama(usuario));
        if (empleado is null || !empleado.VerificarContrasena(contrasena, _hasher))
        {
            var bloqueado = RegistrarFallo(clave) >= ReglasSistema.IntentosMaximos;
            throw new ReglaNegocioException(bloqueado
                ? $"Hiciste demasiados intentos. Esperá {ReglasSistema.EsperaTrasBloqueo.TotalMinutes:0} minuto e intentá de nuevo."
                : "El usuario o la contraseña no son correctos.");
        }

        _intentos.Remove(clave);
        empleado.ActualizarContrasenaAnterior(contrasena!, _hasher);
        return empleado;
    }

    public void CambiarContrasena(Empleado? usuario, string contrasenaActual, string contrasenaNueva)
    {
        var administrador = ExigirSesion(usuario);
        if (!administrador.EsAdministrador)
            throw new ReglaNegocioException("La contraseña de un empleado solo la puede cambiar el administrador, desde «Empleados».");
        if (!administrador.VerificarContrasena(contrasenaActual, _hasher))
            throw new ReglaNegocioException("La contraseña actual no es correcta.");
        administrador.CambiarContrasena(contrasenaNueva, _hasher);
    }

    private void VerificarBloqueo(string clave)
    {
        if (!_intentos.TryGetValue(clave, out var estado) || estado.BloqueadoHasta is not { } hasta)
            return;

        if (_reloj.Ahora < hasta)
        {
            var segundos = (int)Math.Ceiling((hasta - _reloj.Ahora).TotalSeconds);
            throw new ReglaNegocioException($"Hiciste demasiados intentos. Esperá {segundos} segundos e intentá de nuevo.");
        }
        _intentos.Remove(clave);
    }

    private int RegistrarFallo(string clave)
    {
        var fallidos = (_intentos.TryGetValue(clave, out var estado) ? estado.Fallidos : 0) + 1;
        _intentos[clave] = fallidos >= ReglasSistema.IntentosMaximos
            ? (0, _reloj.Ahora + ReglasSistema.EsperaTrasBloqueo)
            : (fallidos, null);
        return fallidos;
    }

    public Empleado AnadirEmpleado(Empleado? usuario, DatosEmpleado datos)
    {
        var admin = ExigirAdministrador(usuario);
        if (DniEnUso(datos.Dni))
            throw new ReglaNegocioException("Ya hay una persona registrada con ese DNI (como empleado o como cliente).");
        if (_empleados.Any(e => e.SeLlama(datos.Usuario)))
            throw new ReglaNegocioException("Ese nombre de usuario ya está en uso. Elegí otro.");

        var empleado = new Empleado(datos.Nombre, datos.Apellido, datos.Dni, datos.Usuario, datos.Contrasena, _hasher);
        _empleados.Add(empleado);
        Registrar(admin, "Alta de empleado", $"Se creó el empleado {empleado.NombreCompleto} (DNI {empleado.Dni}).");
        return empleado;
    }

    public void CambiarContrasenaEmpleado(Empleado? usuario, int dniEmpleado, string contrasenaNueva)
    {
        var admin = ExigirAdministrador(usuario);
        var empleado = EmpleadoActivo(dniEmpleado);
        if (empleado.EsAdministrador)
            throw new ReglaNegocioException("La contraseña del administrador la cambia él mismo desde su sesión.");

        empleado.CambiarContrasena(contrasenaNueva, _hasher);
        Registrar(admin, "Cambio de contraseña de empleado", $"Se cambió la contraseña de {empleado.NombreCompleto}.");
    }

    public void BorrarEmpleado(Empleado? usuario, int dniEmpleado)
    {
        var admin = ExigirAdministrador(usuario);
        var empleado = EmpleadoActivo(dniEmpleado);
        if (empleado.EsAdministrador)
            throw new ReglaNegocioException("El administrador no se puede eliminar ni dar de baja.");
        if (CajaAbiertaDe(empleado.Dni) != null)
            throw new ReglaNegocioException($"{empleado.NombreCompleto} tiene una caja abierta. Cerrala antes de darlo de baja.");

        empleado.DarDeBaja();
        Registrar(admin, "Baja de empleado", $"Se dio de baja a {empleado.NombreCompleto} (DNI {empleado.Dni}).");
    }

    public Empleado ModificarEmpleado(Empleado? usuario, int dniEmpleado, CambiosEmpleado cambios)
    {
        var admin = ExigirAdministrador(usuario);
        var empleado = EmpleadoActivo(dniEmpleado);
        if (empleado.EsAdministrador)
            throw new ReglaNegocioException("El administrador no se modifica desde la lista de empleados.");

        Validador.TextoObligatorio(cambios.Nombre, "El nombre");
        Validador.TextoObligatorio(cambios.Apellido, "El apellido");
        Validador.TextoObligatorio(cambios.Usuario, "El usuario");
        if (_empleados.Any(e => !ReferenceEquals(e, empleado) && e.SeLlama(cambios.Usuario)))
            throw new ReglaNegocioException("Ese nombre de usuario ya está en uso. Elegí otro.");
        var cambiaContrasena = !string.IsNullOrEmpty(cambios.ContrasenaNueva);
        if (cambiaContrasena) Validador.Contrasena(cambios.ContrasenaNueva);

        var antes = $"{empleado.NombreCompleto} (usuario {empleado.Usuario})";
        empleado.Modificar(cambios.Nombre, cambios.Apellido, cambios.Usuario);
        if (cambiaContrasena) empleado.CambiarContrasena(cambios.ContrasenaNueva, _hasher);

        Registrar(admin, "Modificación de empleado",
            $"{antes} → {empleado.NombreCompleto} (usuario {empleado.Usuario})" + (cambiaContrasena ? ", con contraseña nueva." : "."));
        return empleado;
    }

    public void CargarHorasYSueldo(Empleado? usuario, int dniEmpleado, decimal horasTrabajadas, decimal ultimoSueldo)
    {
        ExigirAdministrador(usuario);
        EmpleadoActivo(dniEmpleado).CargarHorasYSueldo(horasTrabajadas, ultimoSueldo);
    }

    private Empleado EmpleadoActivo(int dni) =>
        BuscarEmpleado(dni) is { Activo: true } empleado
            ? empleado
            : throw new ReglaNegocioException("No se encontró un empleado activo con ese DNI.");

    public Cliente AnadirCliente(Empleado? usuario, string nombre, string apellido, int dni)
    {
        var admin = ExigirAdministrador(usuario);
        if (BuscarEmpleado(dni) != null)
            throw new ReglaNegocioException("Ese DNI pertenece a un empleado. Una persona no puede ser empleado y cliente a la vez.");

        var existente = _clientes.FirstOrDefault(c => c.Dni == dni);
        if (existente != null)
        {
            if (existente.Activo)
                throw new ReglaNegocioException("Ya hay un cliente registrado con ese DNI.");
            existente.Reactivar(nombre, apellido);
            Registrar(admin, "Alta de cliente", $"Se volvió a dar de alta a {existente.NombreCompleto} (DNI {existente.Dni}).");
            return existente;
        }

        var cliente = new Cliente(nombre, apellido, dni);
        _clientes.Add(cliente);
        Registrar(admin, "Alta de cliente", $"Se creó la cuenta corriente de {cliente.NombreCompleto} (DNI {cliente.Dni}).");
        return cliente;
    }

    public void BorrarCliente(Empleado? usuario, int dni)
    {
        var admin = ExigirAdministrador(usuario);
        var cliente = ClienteActivo(dni);
        cliente.DarDeBaja();
        Registrar(admin, "Baja de cliente", $"Se dio de baja a {cliente.NombreCompleto} (DNI {cliente.Dni}).");
    }

    private Cliente ClienteActivo(int dni) =>
        BuscarCliente(dni) ?? throw new ReglaNegocioException("No se encontró ese cliente.");

    public Cliente ConsultarCuenta(Empleado? usuario, int dniCliente)
    {
        ExigirSesion(usuario);
        return ClienteActivo(dniCliente);
    }

    public MovimientoCuenta RegistrarPago(Empleado? usuario, int dniCliente, decimal monto)
    {
        var quien = ExigirSesion(usuario);
        if (quien.EsAdministrador)
        {
            var deudor = ClienteActivo(dniCliente);
            var entrega = deudor.Pagar(SiguienteIdMovimiento(), _reloj.Ahora, monto, null, quien.Dni,
                "Entrega de dinero (la recibió el administrador)");
            Registrar(quien, "Entrega de dinero en cuenta corriente",
                $"{deudor.NombreCompleto} entregó {Formato.Moneda(monto)}. Ahora debe {Formato.Moneda(deudor.Deuda)}.");
            return entrega;
        }

        var empleado = ExigirVendedor(quien);
        var caja = CajaAbiertaDe(empleado.Dni)
            ?? throw new ReglaNegocioException("Para cobrar un pago primero tenés que abrir tu caja.");
        var cliente = ClienteActivo(dniCliente);

        var movimiento = cliente.Pagar(SiguienteIdMovimiento(), _reloj.Ahora, monto, caja.Numero, empleado.Dni);
        caja.RegistrarCobro(movimiento.Fecha, monto, cliente.Dni);
        return movimiento;
    }

    public MovimientoCuenta RegistrarCompraManual(Empleado? usuario, int dniCliente, decimal monto, string descripcion)
    {
        var admin = ExigirAdministrador(usuario);
        var cliente = ClienteActivo(dniCliente);
        var movimiento = cliente.CargarCompraManual(SiguienteIdMovimiento(), _reloj.Ahora, monto, descripcion, admin.Dni);
        Registrar(admin, "Compra a cuenta corriente cargada",
            $"{cliente.NombreCompleto}: {Formato.Moneda(monto)} ({movimiento.Descripcion}).");
        return movimiento;
    }

    public MovimientoCuenta ModificarCompraManual(Empleado? usuario, int idMovimiento, decimal nuevoMonto, string nuevaDescripcion)
    {
        var admin = ExigirAdministrador(usuario);
        var cliente = ClienteDelMovimiento(idMovimiento);
        var anterior = cliente.ModificarCompraManual(idMovimiento, nuevoMonto, nuevaDescripcion);
        Registrar(admin, "Compra a cuenta corriente modificada",
            $"{cliente.NombreCompleto}: de {Formato.Moneda(anterior)} a {Formato.Moneda(nuevoMonto)}.");
        return cliente.BuscarMovimiento(idMovimiento)!;
    }

    public void AnularCompraManual(Empleado? usuario, int idMovimiento, string motivo)
    {
        var admin = ExigirAdministrador(usuario);
        var cliente = ClienteDelMovimiento(idMovimiento);
        var movimiento = cliente.AnularCompraManual(idMovimiento, motivo);
        Registrar(admin, "Compra a cuenta corriente anulada",
            $"{cliente.NombreCompleto}: {Formato.Moneda(movimiento.Monto)}. Motivo: {movimiento.MotivoAnulacion}.");
    }

    private Cliente ClienteDelMovimiento(int idMovimiento)
    {
        var cliente = _clientes.FirstOrDefault(c => c.BuscarMovimiento(idMovimiento) != null)
            ?? throw new ReglaNegocioException("No se encontró ese movimiento.");
        if (!cliente.Activo) throw new ReglaNegocioException("No se encontró ese cliente.");
        return cliente;
    }
}
