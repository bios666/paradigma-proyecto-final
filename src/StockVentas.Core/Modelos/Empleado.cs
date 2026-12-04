namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA: un Empleado «es una» Persona; hereda nombre, apellido y DNI (con base(...)) y agrega
/// usuario y contraseña. A su vez es la superclase de Administrador.
/// </summary>
[JsonDerivedType(typeof(Empleado), "empleado")]
[JsonDerivedType(typeof(Administrador), "administrador")]
public class Empleado : Persona
{
    [JsonInclude] public string Usuario { get; private set; } = string.Empty;
    [JsonInclude] public bool Activo { get; private set; } = true;
    [JsonInclude] public decimal HorasTrabajadas { get; private set; }

    [JsonInclude] public decimal Sueldo { get; private set; }

    [JsonInclude, JsonPropertyName("ContrasenaHash")]
    private string _contrasenaHash = string.Empty;

    [JsonInclude, JsonPropertyName("ContrasenaSinMayusculas")]
    private bool _contrasenaSinMayusculas;

    [JsonConstructor]
    protected Empleado() { }

    internal Empleado(string nombre, string apellido, int dni, string usuario, string contrasena, IHasherContrasenas hasher)
        : base(nombre, apellido, dni)
    {
        Usuario = Validador.TextoObligatorio(usuario, "El usuario");
        CambiarContrasena(contrasena, hasher);
    }

    protected Empleado(string nombreParaMostrar, string contrasena, IHasherContrasenas hasher) : base(nombreParaMostrar)
    {
        Usuario = nombreParaMostrar;
        CambiarContrasena(contrasena, hasher);
    }

    // POLIMORFISMO: redefine (override) Rol y MostrarInfo de Persona. EsAdministrador y PuedeVender son
    // virtuales: el Administrador los redefine y responde distinto.
    public override string Rol => "Empleado";

    public override string MostrarInfo() => $"{base.MostrarInfo()} - Usuario: {Usuario}{(Activo ? "" : " (dado de baja)")}";

    public virtual bool EsAdministrador => false;

    public virtual bool PuedeVender => true;

    public bool VerificarContrasena(string? contrasena, IHasherContrasenas hasher) =>
        !string.IsNullOrEmpty(contrasena) &&
        hasher.Verificar(_contrasenaSinMayusculas ? SinMayusculas(contrasena) : contrasena, _contrasenaHash);

    private static string SinMayusculas(string contrasena) => contrasena.ToLowerInvariant();

    public bool SeLlama(string? usuario) =>
        string.Equals(Usuario, usuario?.Trim(), StringComparison.OrdinalIgnoreCase);

    internal void CambiarContrasena(string? nueva, IHasherContrasenas hasher)
    {
        Validador.Contrasena(nueva);
        _contrasenaHash = hasher.Hashear(SinMayusculas(nueva!));
        _contrasenaSinMayusculas = true;
    }

    internal void ActualizarContrasenaAnterior(string contrasena, IHasherContrasenas hasher)
    {
        if (_contrasenaSinMayusculas) return;
        _contrasenaHash = hasher.Hashear(SinMayusculas(contrasena));
        _contrasenaSinMayusculas = true;
    }

    internal void DarDeBaja() => Activo = false;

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
