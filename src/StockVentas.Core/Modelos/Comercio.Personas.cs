namespace StockVentas.Core.Modelos;

/// <summary>Comercio: administrador, inicio de sesión, empleados, clientes y cuenta corriente.</summary>
public partial class Comercio
{
    // Intentos fallidos de inicio de sesión. Se guardan solo en memoria (se reinician al cerrar el programa).
    private const string ClaveRecuperacion = "__recuperacion__";
    private const string ClaveAdministrador = "__administrador__";

    /// <summary>Acciones con las que se anotan en la bitácora las advertencias del botón ⚠️.</summary>
    public const string AccionIntentoFallido = "Intento fallido de ingreso";
    public const string AccionIntentosExcedidos = "Límite de intentos excedido";
    public const string AccionVentaVencido = "Venta de producto vencido";

    /// <summary>Cuántos intentos seguidos se permiten antes de bloquear el ingreso.</summary>
    public int IntentosPermitidos => ReglasSistema.IntentosMaximos;

    /// <summary>
    /// Advertencias para el botón ⚠️ del administrador: el registro de cada intento fallido para entrar a la
    /// administración («Intento 3 de 5»), de cada vez que se superó el límite y de cada venta de un producto
    /// vencido (con quién lo vendió). Del más nuevo al más viejo. Los productos vencidos o por vencer que
    /// todavía están en stock se piden aparte con <see cref="AvisosDeVencimiento"/>, y los que llegaron a su
    /// stock mínimo con <see cref="ProductosConPocoStock"/>.
    /// </summary>
    public IReadOnlyList<EntradaBitacora> Advertencias(Empleado? usuario)
    {
        ExigirAdministrador(usuario);
        return _bitacora.Where(b => b.Accion is AccionIntentoFallido or AccionIntentosExcedidos or AccionVentaVencido)
                        .Reverse().ToList();
    }

    /// <summary>Cuántas advertencias son nuevas (no se marcaron como vistas): es el número del botón ⚠️.</summary>
    public int ContarAdvertenciasNuevas(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var hoy = _reloj.Ahora;
        return Advertencias(admin).Count(e => !admin.VioEvento(e.Fecha)) +
               AvisosDeProductos(hoy).Count(clave => !admin.VioAviso(clave));
    }

    /// <summary>«Marcar como visto»: todo lo que hay hasta ahora deja de contarse como nuevo.</summary>
    public void MarcarAdvertenciasVistas(Empleado? usuario)
    {
        var admin = ExigirAdministrador(usuario);
        var hoy = _reloj.Ahora;
        admin.MarcarAdvertenciasVistas(hoy, AvisosDeProductos(hoy));
    }

    /// <summary>Los avisos de los productos que hay hoy: vencidos o por vencer, y con poco stock (o sin stock).</summary>
    private IEnumerable<string> AvisosDeProductos(DateTime hoy) =>
        AvisosDeVencimiento.Select(p => p.ClaveAvisoVencimiento(hoy))
            .Concat(ProductosConPocoStock.Select(p => p.ClaveAvisoStock));

    /// <summary>Anota el intento fallido y, si fue el último permitido, también el bloqueo.</summary>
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

    // ================= Consultas =================

    [JsonIgnore] // vista de solo lectura de la lista privada
    public IReadOnlyList<Empleado> Empleados => _empleados;

    /// <summary>Empleados que venden (no incluye al administrador).</summary>
    public IReadOnlyList<Empleado> EmpleadosActivos =>
        _empleados.Where(e => e.Activo && !e.EsAdministrador).OrderBy(e => e.Apellido).ThenBy(e => e.Nombre).ToList();

    public bool ExisteAdministrador => _empleados.Any(e => e.EsAdministrador);

    public Empleado? BuscarEmpleado(int dni) => _empleados.FirstOrDefault(e => e.Dni == dni);

    /// <summary>Cliente activo con ese DNI, o null.</summary>
    public Cliente? BuscarCliente(int dni) => _clientes.FirstOrDefault(c => c.Activo && c.Dni == dni);

    /// <summary>Busca por DNI o por parte del nombre o apellido.</summary>
    public IReadOnlyList<Cliente> BuscarClientes(string? texto) =>
        Filtrar(_clientes.Where(c => c.Activo), texto).OrderBy(c => c.Apellido).ThenBy(c => c.Nombre).ToList();

    public IReadOnlyList<Cliente> ClientesConDeuda =>
        _clientes.Where(c => c.Activo && c.Deuda > 0).OrderByDescending(c => c.Deuda).ToList();

    // ================= Administrador =================

    /// <summary>
    /// Primer inicio: se define, una única vez, la contraseña del administrador. Devuelve la contraseña y
    /// las contraseñas de respaldo para armar el archivo .txt; el sistema solo conserva sus hashes.
    /// </summary>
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

    /// <summary>Entrada a la administración: solo con la contraseña del administrador.</summary>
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

    /// <summary>Genera contraseñas de respaldo nuevas (las anteriores dejan de servir). Pide la contraseña actual.</summary>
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

    /// <summary>
    /// Paso 1 de la recuperación: comprueba la clave de recuperación (contraseña de respaldo) sin cambiar nada.
    /// Un error cuenta como intento fallido, igual que al entrar.
    /// </summary>
    public void VerificarCodigoRecuperacion(string? codigoRespaldo)
    {
        VerificarBloqueo(ClaveRecuperacion);
        AdministradorConCodigo(codigoRespaldo);
    }

    /// <summary>Entra como administrador con una contraseña de respaldo (reutilizable) y fija una contraseña nueva.</summary>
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

    // ================= Inicio de sesión =================

    /// <summary>Inicio de sesión de los empleados (usuario y contraseña). El administrador entra aparte.</summary>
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

    /// <summary>
    /// El administrador cambia su propia contraseña («Mi cuenta»). Los empleados no cambian la suya: se la cambia el
    /// administrador desde «Empleados» (<see cref="ModificarEmpleado"/>).
    /// </summary>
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

    /// <summary>Cuenta un fallo y devuelve su número (1, 2, …). Al llegar al máximo, bloquea el ingreso.</summary>
    private int RegistrarFallo(string clave)
    {
        var fallidos = (_intentos.TryGetValue(clave, out var estado) ? estado.Fallidos : 0) + 1;
        _intentos[clave] = fallidos >= ReglasSistema.IntentosMaximos
            ? (0, _reloj.Ahora + ReglasSistema.EsperaTrasBloqueo)
            : (fallidos, null);
        return fallidos;
    }

    // ================= Empleados (anadir/borrar/modificarEmpleado del diagrama) =================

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

    /// <summary>Baja lógica. El administrador no se puede dar de baja.</summary>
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

    /// <summary>
    /// modificarEmpleado() del diagrama: nombre, apellido, usuario y, si se escribe, una contraseña nueva.
    /// Valida todo antes de cambiar nada, así un error no deja al empleado a medio modificar.
    /// </summary>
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

    // ================= Clientes =================

    /// <summary>
    /// Alta de cliente (abre su cuenta corriente). Solo el administrador: el empleado únicamente cambia la deuda
    /// (vendiendo a cuenta corriente o cobrando una entrega). Si existía y estaba dado de baja, se reactiva.
    /// </summary>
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

    /// <summary>Baja lógica. Solo el administrador y solo si el cliente no tiene deuda.</summary>
    public void BorrarCliente(Empleado? usuario, int dni)
    {
        var admin = ExigirAdministrador(usuario);
        var cliente = ClienteActivo(dni);
        cliente.DarDeBaja();
        Registrar(admin, "Baja de cliente", $"Se dio de baja a {cliente.NombreCompleto} (DNI {cliente.Dni}).");
    }

    private Cliente ClienteActivo(int dni) =>
        BuscarCliente(dni) ?? throw new ReglaNegocioException("No se encontró ese cliente.");

    // ================= Cuenta corriente =================

    /// <summary>consultarCuenta() del diagrama: el cliente con sus movimientos.</summary>
    public Cliente ConsultarCuenta(Empleado? usuario, int dniCliente)
    {
        ExigirSesion(usuario);
        return ClienteActivo(dniCliente);
    }

    /// <summary>
    /// modificarCuentaCorriente(): el cliente entrega dinero y se resta de su deuda. Si lo cobra un empleado, entra
    /// como efectivo en su caja (tiene que tenerla abierta). Si lo recibe el administrador, que no tiene caja, solo
    /// baja la deuda y queda anotado en el registro de operaciones.
    /// </summary>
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
