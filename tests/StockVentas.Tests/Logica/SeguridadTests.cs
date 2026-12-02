using System.Text;
using System.Text.Json.Nodes;
using StockVentas.Infrastructure.Almacenamiento;

namespace StockVentas.Tests.Logica;

public class SeguridadTests
{
    [Fact]
    public void La_contrasena_se_guarda_como_hash_nunca_en_texto_plano()
    {
        var e = new Entorno();
        e.NuevoEmpleado();
        var json = JsonSerializer.Serialize(e.Comercio, RepositorioJson.Opciones);

        Assert.DoesNotContain("clave123", json);
        Assert.DoesNotContain(Entorno.ContrasenaAdmin, json);
        Assert.Contains("pbkdf2-sha256$", json);
    }

    [Fact]
    public void Inicio_de_sesion_correcto_ignora_mayusculas_del_usuario()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Same(empleado, e.Comercio.IniciarSesion(" JUAN ", "clave123"));
    }

    [Fact]
    public void La_contrasena_no_distingue_mayusculas_de_minusculas()
    {
        var e = new Entorno();
        var empleado = e.Comercio.AnadirEmpleado(e.Admin, new DatosEmpleado("Juan", "Pérez", 30111222, "juan", "Clave123"));

        Assert.Same(empleado, e.Comercio.IniciarSesion("juan", "clave123"));
        Assert.Same(empleado, e.Comercio.IniciarSesion("juan", "CLAVE123"));
        Assert.Same(empleado, e.Comercio.IniciarSesion("juan", "Clave123"));
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "clave124"));

        // También la del administrador.
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador(Entorno.ContrasenaAdmin.ToUpperInvariant()));
    }

    [Fact]
    public void Una_contrasena_guardada_por_la_version_anterior_se_actualiza_al_entrar()
    {
        var e = new Entorno();
        e.Comercio.AnadirEmpleado(e.Admin, new DatosEmpleado("Juan", "Pérez", 30111222, "juan", "otra123"));

        // Así guardaba la versión anterior: el hash de la contraseña tal como se escribió, sin la marca nueva.
        var json = JsonNode.Parse(JsonSerializer.Serialize(e.Comercio, RepositorioJson.Opciones))!;
        var guardado = json["Empleados"]!.AsArray().Single(x => (int)x!["Dni"]! == 30111222)!;
        guardado["ContrasenaHash"] = e.Hasher.Hashear("Clave123");
        guardado.AsObject().Remove("ContrasenaSinMayusculas");
        var comercio = RepositorioJson.Leer(Encoding.UTF8.GetBytes(json.ToJsonString()));
        comercio.Conectar(e.Reloj, e.Hasher, e.Respaldo);

        // Hasta entrar con ella, solo sirve tal como se escribió…
        Assert.Throws<ReglaNegocioException>(() => comercio.IniciarSesion("juan", "clave123"));
        comercio.IniciarSesion("juan", "Clave123");

        // …y desde ahí, con mayúsculas o minúsculas.
        Assert.NotNull(comercio.IniciarSesion("juan", "clave123"));
        Assert.NotNull(comercio.IniciarSesion("juan", "CLAVE123"));
    }

    [Fact]
    public void Contrasena_incorrecta_es_rechazada_con_mensaje_claro()
    {
        var e = new Entorno();
        e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "otra"));
        Assert.Equal("El usuario o la contraseña no son correctos.", ex.Message);
    }

    [Fact]
    public void Tras_cinco_intentos_fallidos_hay_que_esperar_un_minuto()
    {
        var e = new Entorno();
        e.NuevoEmpleado();
        for (var i = 0; i < 5; i++)
            Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "mal"));

        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "clave123"));
        Assert.Contains("Esperá", ex.Message);

        e.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        Assert.NotNull(e.Comercio.IniciarSesion("juan", "clave123"));
    }

    [Fact]
    public void Un_empleado_dado_de_baja_no_puede_entrar()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        e.Comercio.BorrarEmpleado(e.Admin, empleado.Dni);
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "clave123"));
    }

    [Fact]
    public void Solo_el_administrador_cambia_su_contrasena_y_pide_la_actual()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.CambiarContrasena(e.Admin, "mal", "nueva123"));
        e.Comercio.CambiarContrasena(e.Admin, Entorno.ContrasenaAdmin, "nueva123");
        Assert.True(e.Admin.VerificarContrasena("nueva123", e.Hasher));

        // El empleado no cambia la suya: se la cambia el administrador desde «Empleados».
        var empleado = e.NuevoEmpleado();
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.CambiarContrasena(empleado, "clave123", "otra123"));
        Assert.Contains("solo la puede cambiar el administrador", ex.Message);
        Assert.True(empleado.VerificarContrasena("clave123", e.Hasher));
    }

    [Fact]
    public void Se_generan_dos_codigos_de_respaldo_y_solo_se_guardan_sus_hashes()
    {
        var e = new Entorno();
        Assert.Equal(2, e.Credenciales.CodigosRespaldo.Count);
        Assert.Equal(2, e.Admin.CodigosDisponibles);

        var json = JsonSerializer.Serialize(e.Comercio, RepositorioJson.Opciones);
        Assert.All(e.Credenciales.CodigosRespaldo, c => Assert.DoesNotContain(c, json));
    }

    [Fact]
    public void Un_codigo_de_respaldo_recupera_el_acceso_y_se_puede_volver_a_usar()
    {
        var e = new Entorno();
        var codigo = e.Credenciales.CodigosRespaldo[0];

        e.Comercio.RecuperarAdministrador(codigo.ToLowerInvariant(), "nueva123");
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador("nueva123"));

        e.Comercio.RecuperarAdministrador(codigo, "otra1234");
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador("otra1234"));
        Assert.Equal(2, e.Admin.CodigosDisponibles);
    }

    [Fact]
    public void La_misma_contrasena_de_respaldo_sirve_ilimitadas_veces()
    {
        var e = new Entorno();
        var codigo = e.Credenciales.CodigosRespaldo[0];

        for (var i = 0; i < 20; i++)
        {
            e.Comercio.RecuperarAdministrador(codigo, $"nueva{i:00}x");
            Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador($"nueva{i:00}x"));
        }
        Assert.Equal(2, e.Admin.CodigosDisponibles);
    }

    [Fact]
    public void Cada_intento_fallido_del_administrador_queda_registrado_con_su_numero()
    {
        var e = new Entorno();
        for (var i = 0; i < 3; i++)
            Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesionAdministrador("mal"));

        var advertencias = e.Comercio.Advertencias(e.Admin);
        Assert.Equal(3, advertencias.Count);
        Assert.StartsWith("Intento 3 de 5", advertencias[0].Detalle); // la más nueva primero
        Assert.StartsWith("Intento 1 de 5", advertencias[2].Detalle);
        Assert.All(advertencias, a => Assert.Equal(Comercio.AccionIntentoFallido, a.Accion));
        Assert.Equal(5, e.Comercio.IntentosPermitidos);
    }

    [Fact]
    public void Superar_el_limite_agrega_la_advertencia_de_bloqueo()
    {
        var e = new Entorno();
        for (var i = 0; i < 5; i++)
            Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesionAdministrador("mal"));

        var advertencias = e.Comercio.Advertencias(e.Admin);
        Assert.Equal(6, advertencias.Count); // 5 intentos + 1 bloqueo
        Assert.Equal(Comercio.AccionIntentosExcedidos, advertencias[0].Accion);
        Assert.StartsWith("Intento 5 de 5", advertencias[1].Detalle);
    }

    [Fact]
    public void Los_intentos_con_contrasenas_de_respaldo_tambien_quedan_registrados()
    {
        var e = new Entorno();
        for (var i = 0; i < 5; i++)
            Assert.Throws<ReglaNegocioException>(() => e.Comercio.RecuperarAdministrador("AAAA-BBBB-CCCC", "nueva123"));

        var advertencias = e.Comercio.Advertencias(e.Admin);
        Assert.Equal(Comercio.AccionIntentosExcedidos, advertencias[0].Accion);
        Assert.Contains("contraseña de respaldo", advertencias[1].Detalle);
    }

    [Fact]
    public void Los_errores_de_los_empleados_no_son_advertencias_del_administrador()
    {
        var e = new Entorno();
        e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("juan", "mal"));
        Assert.Empty(e.Comercio.Advertencias(e.Admin));
    }

    [Fact]
    public void Las_advertencias_solo_las_ve_el_administrador()
    {
        var e = new Entorno();
        var empleado = e.NuevoEmpleado();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.Advertencias(empleado));
    }

    [Fact]
    public void Un_codigo_invalido_no_recupera_nada()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RecuperarAdministrador("AAAA-BBBB-CCCC", "nueva123"));
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador(Entorno.ContrasenaAdmin));
    }

    [Fact]
    public void Regenerar_codigos_invalida_los_anteriores_y_pide_la_contrasena()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.RegenerarCodigos(e.Admin, "mal"));

        var nuevas = e.Comercio.RegenerarCodigos(e.Admin, Entorno.ContrasenaAdmin);

        Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.RecuperarAdministrador(e.Credenciales.CodigosRespaldo[0], "nueva123"));
        e.Comercio.RecuperarAdministrador(nuevas.CodigosRespaldo[0], "nueva123");
    }

    [Fact]
    public void El_archivo_de_credenciales_tiene_el_formato_pedido_y_no_incluye_la_contrasena()
    {
        var e = new Entorno();
        var texto = ArchivoCredenciales.ConstruirTexto(e.Credenciales, new DateTime(2026, 11, 19, 19, 28, 0));

        var esperado = string.Join(Environment.NewLine, new[]
        {
            "SISTEMA DE GESTIÓN DE STOCK Y VENTAS",
            "CREDENCIALES DEL ADMINISTRADOR - CONFIDENCIAL",
            "Generado el 19/11/2026 19:28",
            "",
            "Contraseñas de respaldo (se pueden usar todas las veces que haga falta si olvidás la contraseña):",
        }.Concat(e.Credenciales.CodigosRespaldo.Select((c, i) => $"  {i + 1,2}. {c}"))
         .Concat(new[]
        {
            "",
            "Si cambiás la contraseña o generás contraseñas nuevas, las de este archivo dejaran de funcionar.",
            "",
        }));

        Assert.Equal(esperado, texto);
        Assert.DoesNotContain(Entorno.ContrasenaAdmin, texto);
    }

    [Fact]
    public void Solo_puede_existir_un_administrador()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.CrearAdministrador("otra1234"));
    }

    [Fact]
    public void El_administrador_solo_tiene_contrasena_y_entra_con_ella()
    {
        var e = new Entorno();

        Assert.Equal(0, e.Admin.Dni);
        Assert.Equal("Administrador", e.Admin.NombreCompleto);
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador(Entorno.ContrasenaAdmin));
        var ex = Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesionAdministrador("mal"));
        Assert.Equal("La contraseña del administrador no es correcta.", ex.Message);
    }

    [Fact]
    public void El_administrador_no_entra_por_el_formulario_de_empleados()
    {
        var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesion("Administrador", Entorno.ContrasenaAdmin));
    }

    [Fact]
    public void La_contrasena_del_administrador_se_bloquea_tras_cinco_intentos()
    {
        var e = new Entorno();
        for (var i = 0; i < 5; i++)
            Assert.Throws<ReglaNegocioException>(() => e.Comercio.IniciarSesionAdministrador("mal"));

        Assert.Contains("Esperá", Assert.Throws<ReglaNegocioException>(() =>
            e.Comercio.IniciarSesionAdministrador(Entorno.ContrasenaAdmin)).Message);
        e.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        Assert.Same(e.Admin, e.Comercio.IniciarSesionAdministrador(Entorno.ContrasenaAdmin));
    }

    [Fact]
    public void Contrasena_del_administrador_corta_es_rechazada()
    {
        var comercio = new Comercio(hasher: new HasherPbkdf2(1000));
        Assert.Throws<ReglaNegocioException>(() => comercio.CrearAdministrador("123"));
        Assert.False(comercio.ExisteAdministrador);
    }
}
