namespace StockVentas.Tests.Pantallas;

/// <summary>
/// Inicio de Sesión: se elige el perfil (Administrador o Empleado); el administrador entra con su contraseña o,
/// si la olvidó, con la clave de recuperación y una contraseña nueva. «← Atrás» vuelve un paso.
/// </summary>
public class IngresoTests
{
    private static MainWindowViewModel Abrir(EntornoPantallas e)
    {
        var principal = new MainWindowViewModel(e.Contexto);
        principal.Iniciar();
        return principal;
    }

    [Fact]
    public void Lo_primero_es_elegir_el_perfil()
    {
        using var e = new EntornoPantallas();
        var principal = Abrir(e);
        var inicio = Assert.IsType<InicioSesionViewModel>(principal.Actual);
        Assert.True(principal.MostrarFondoIngreso);

        inicio.AdministradorCommand.Execute(null);
        var admin = Assert.IsType<IngresoAdministradorViewModel>(principal.Actual);
        admin.AtrasCommand.Execute(null);
        inicio = Assert.IsType<InicioSesionViewModel>(principal.Actual);

        inicio.EmpleadoCommand.Execute(null);
        var empleado = Assert.IsType<LoginViewModel>(principal.Actual);
        empleado.AtrasCommand.Execute(null);
        Assert.IsType<InicioSesionViewModel>(principal.Actual);
    }

    [Fact]
    public void El_empleado_entra_con_usuario_y_contrasena()
    {
        using var e = new EntornoPantallas();
        var juan = e.CrearEmpleado();
        var principal = Abrir(e);
        ((InicioSesionViewModel)principal.Actual!).EmpleadoCommand.Execute(null);
        var login = (LoginViewModel)principal.Actual!;

        login.Usuario = "juan";
        login.Contrasena = "mal";
        login.EntrarCommand.Execute(null);
        Assert.NotNull(login.MensajeError);
        Assert.Equal(string.Empty, login.Contrasena);

        login.Contrasena = "clave123";
        login.EntrarCommand.Execute(null);
        var shell = Assert.IsType<ShellViewModel>(principal.Actual);
        Assert.False(principal.MostrarFondoIngreso);
        Assert.Equal(juan.Dni, e.Sesion.Usuario!.Dni);
        Assert.False(shell.EsAdministrador);
    }

    [Fact]
    public void El_administrador_entra_solo_con_su_contrasena()
    {
        using var e = new EntornoPantallas();
        var principal = Abrir(e);
        ((InicioSesionViewModel)principal.Actual!).AdministradorCommand.Execute(null);
        var ingreso = (IngresoAdministradorViewModel)principal.Actual!;

        ingreso.Contrasena = "admin123";
        ingreso.EntrarCommand.Execute(null);

        Assert.True(Assert.IsType<ShellViewModel>(principal.Actual).EsAdministrador);
    }

    [Fact]
    public async Task Con_la_clave_de_recuperacion_se_elige_una_contrasena_nueva_y_se_entra()
    {
        using var e = new EntornoPantallas();
        var principal = Abrir(e);
        ((InicioSesionViewModel)principal.Actual!).AdministradorCommand.Execute(null);
        ((IngresoAdministradorViewModel)principal.Actual!).OlvideMiContrasenaCommand.Execute(null);
        var recuperar = Assert.IsType<RecuperarViewModel>(principal.Actual);

        // Clave equivocada: se explica, no se pasa al paso 2 y queda como advertencia.
        recuperar.Codigo = "ABCD-EFGH-JKLM";
        recuperar.EntrarCommand.Execute(null);
        Assert.Contains("clave de recuperación no es válida", recuperar.MensajeError);
        Assert.False(recuperar.CodigoAceptado);
        Assert.Single(e.Servicios.Comercio.Advertencias(e.Admin));

        // Clave correcta: paso 2.
        recuperar.Codigo = e.Credenciales.CodigosRespaldo[0];
        recuperar.EntrarCommand.Execute(null);
        Assert.Null(recuperar.MensajeError);
        Assert.True(recuperar.CodigoAceptado);

        recuperar.NuevaContrasena = "nueva456";
        recuperar.RepetirContrasena = "otra456";
        await recuperar.GuardarYEntrarCommand.ExecuteAsync(null);
        Assert.Contains("no coinciden", recuperar.MensajeError);

        recuperar.RepetirContrasena = "nueva456";
        await recuperar.GuardarYEntrarCommand.ExecuteAsync(null);

        Assert.True(Assert.IsType<ShellViewModel>(principal.Actual).EsAdministrador); // entró
        Assert.Contains("contraseña nueva", Assert.Single(e.Dialogos.Informes));
        var reabierto = new Contenedor(e.Rutas).Comercio;
        Assert.True(reabierto.IniciarSesionAdministrador("nueva456").EsAdministrador);
        Assert.Throws<ReglaNegocioException>(() => reabierto.IniciarSesionAdministrador("admin123"));
    }

    [Fact]
    public void Desde_la_recuperacion_atras_vuelve_al_administrador()
    {
        using var e = new EntornoPantallas();
        var principal = Abrir(e);
        e.Contexto.Navegador.IrARecuperar();
        ((RecuperarViewModel)principal.Actual!).AtrasCommand.Execute(null);
        Assert.IsType<IngresoAdministradorViewModel>(principal.Actual);
    }

    [Fact]
    public void Verificar_la_clave_no_cambia_nada_y_los_errores_bloquean_como_al_entrar()
    {
        using var e = new EntornoPantallas();
        var comercio = e.Servicios.Comercio;
        comercio.VerificarCodigoRecuperacion(e.Credenciales.CodigosRespaldo[1]); // válida: no lanza
        Assert.True(comercio.IniciarSesionAdministrador("admin123").EsAdministrador); // la contraseña no cambió

        for (var i = 0; i < ReglasSistema.IntentosMaximos; i++)
            Assert.Throws<ReglaNegocioException>(() => comercio.VerificarCodigoRecuperacion("mal"));
        var ex = Assert.Throws<ReglaNegocioException>(() => comercio.VerificarCodigoRecuperacion(e.Credenciales.CodigosRespaldo[0]));
        Assert.Contains("demasiados intentos", ex.Message);
    }
}
