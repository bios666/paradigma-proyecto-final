namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA (especialización): el Administrador «es un» Empleado con más responsabilidades.
/// POLIMORFISMO: responde distinto a los mensajes <see cref="Rol"/>, <see cref="EsAdministrador"/>,
/// <see cref="PuedeVender"/> y <see cref="MostrarInfo"/>. No vende ni tiene caja: eso lo hacen los empleados.
/// Es único en el sistema y NO tiene datos personales (nombre, DNI ni usuario): se entra a la
/// administración solo con su contraseña. Guarda además los hashes de sus contraseñas de respaldo.
/// </summary>
public class Administrador : Empleado
{
    [JsonInclude, JsonPropertyName("CodigosRespaldoHash")]
    private List<string> _codigosHash = new();

    /// <summary>Última vez que marcó las advertencias como vistas. Lo que pasó después es nuevo.</summary>
    [JsonInclude] public DateTime? AdvertenciasVistasHasta { get; private set; }

    /// <summary>
    /// Avisos de productos que ya vio: vencimientos (<see cref="Producto.ClaveAvisoVencimiento"/>) y stock mínimo
    /// (<see cref="Producto.ClaveAvisoStock"/>). Se guarda con el nombre de antes para leer los datos ya guardados.
    /// </summary>
    [JsonInclude, JsonPropertyName("VencimientosVistos")]
    private List<string> _avisosVistos = new();

    [JsonConstructor]
    private Administrador() { }

    public const string NombreFijo = "Administrador";

    internal Administrador(string contrasena, IReadOnlyList<string> codigosRespaldo, IHasherContrasenas hasher)
        : base(NombreFijo, contrasena, hasher)
    {
        ReemplazarCodigos(codigosRespaldo, hasher);
    }

    public override string Rol => "Administrador";
    public override bool EsAdministrador => true;
    public override bool PuedeVender => false;
    public override string MostrarInfo() => $"Administrador ({CodigosDisponibles} contraseñas de respaldo disponibles)";

    public int CodigosDisponibles => _codigosHash.Count;

    // ---- Advertencias vistas: el administrador recuerda qué ya leyó ----

    public bool VioEvento(DateTime fecha) => AdvertenciasVistasHasta is { } visto && fecha <= visto;

    public bool VioAviso(string claveAviso) => _avisosVistos.Contains(claveAviso);

    internal void MarcarAdvertenciasVistas(DateTime ahora, IEnumerable<string> avisosDeProductosActuales)
    {
        AdvertenciasVistasHasta = ahora;
        _avisosVistos = avisosDeProductosActuales.Distinct().ToList(); // los viejos ya no hacen falta
    }

    /// <summary>Los códigos anteriores dejan de servir.</summary>
    internal void ReemplazarCodigos(IReadOnlyList<string> codigos, IHasherContrasenas hasher) =>
        _codigosHash = codigos.Select(c => hasher.Hashear(CodigosRespaldo.Normalizar(c))).ToList();

    /// <summary>¿Es una de sus contraseñas de respaldo? No se gastan: se pueden volver a usar.</summary>
    internal bool VerificarCodigo(string? codigo, IHasherContrasenas hasher)
    {
        var normalizado = CodigosRespaldo.Normalizar(codigo);
        return normalizado.Length > 0 && _codigosHash.Any(h => hasher.Verificar(normalizado, h));
    }
}
