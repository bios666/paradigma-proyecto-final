namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA: un Empleado «es una» Persona; hereda nombre, apellido y DNI y agrega lo suyo.
/// La contraseña es un secreto del objeto: se guarda solo su hash y nadie de afuera la puede leer.
/// Solo se puede preguntar «¿esta contraseña es la tuya?» con <see cref="VerificarContrasena"/>.
/// </summary>
[JsonDerivedType(typeof(Empleado), "empleado")]
[JsonDerivedType(typeof(Administrador), "administrador")]
public class Empleado : Persona
{
    [JsonInclude] public string Usuario { get; private set; } = string.Empty;
    [JsonInclude] public bool Activo { get; private set; } = true;
    [JsonInclude] public decimal HorasTrabajadas { get; private set; }

    /// <summary>Último sueldo pagado, según la nota del diagrama.</summary>
    [JsonInclude] public decimal Sueldo { get; private set; }

    [JsonInclude, JsonPropertyName("ContrasenaHash")]
    private string _contrasenaHash = string.Empty;

    [JsonConstructor]
    protected Empleado() { }

    internal Empleado(string nombre, string apellido, int dni, string usuario, string contrasena, IHasherContrasenas hasher)
        : base(nombre, apellido, dni)
    {
        Usuario = Validador.TextoObligatorio(usuario, "El usuario");
        CambiarContrasena(contrasena, hasher);
    }

    /// <summary>Lo usa el Administrador, que no tiene datos personales: solo un nombre fijo y su contraseña.</summary>
    protected Empleado(string nombreParaMostrar, string contrasena, IHasherContrasenas hasher) : base(nombreParaMostrar)
    {
        Usuario = nombreParaMostrar;
        CambiarContrasena(contrasena, hasher);
    }

    // ---- POLIMORFISMO: el Administrador redefine (override) estas respuestas ----

    public override string Rol => "Empleado";

    public override string MostrarInfo() => $"{base.MostrarInfo()} - Usuario: {Usuario}{(Activo ? "" : " (dado de baja)")}";

    /// <summary>¿Puede hacer las tareas del administrador? El empleado no.</summary>
    public virtual bool EsAdministrador => false;

    /// <summary>¿Vende y tiene su propia caja? El empleado sí.</summary>
    public virtual bool PuedeVender => true;

    // ---- Comportamiento ----

    public bool VerificarContrasena(string? contrasena, IHasherContrasenas hasher) =>
        !string.IsNullOrEmpty(contrasena) && hasher.Verificar(contrasena, _contrasenaHash);

    /// <summary>Compara el usuario sin distinguir mayúsculas.</summary>
    public bool SeLlama(string? usuario) =>
        string.Equals(Usuario, usuario?.Trim(), StringComparison.OrdinalIgnoreCase);

    internal void CambiarContrasena(string? nueva, IHasherContrasenas hasher)
    {
        Validador.Contrasena(nueva);
        _contrasenaHash = hasher.Hashear(nueva!);
    }

    internal void DarDeBaja() => Activo = false;

    /// <summary>Cambia nombre, apellido y usuario. Primero valida todo; recién después modifica.</summary>
    internal void Modificar(string nombre, string apellido, string usuario)
    {
        var usuarioLimpio = Validador.TextoObligatorio(usuario, "El usuario");
        CambiarNombre(nombre, apellido);
        Usuario = usuarioLimpio;
    }

    internal void CargarHorasYSueldo(decimal horas, decimal sueldo)
    {
        Validador.MontoNoNegativo(horas, "Las horas trabajadas");
        Validador.MontoNoNegativo(sueldo, "El sueldo");
        HorasTrabajadas = horas;
        Sueldo = sueldo;
    }
}
