namespace StockVentas.Core.Modelos;

/// <summary>
/// HERENCIA (especialización): el Administrador «es un» Empleado con más responsabilidades.
/// POLIMORFISMO: responde distinto a los mensajes Rol, EsAdministrador, PuedeVender y MostrarInfo.
/// </summary>
public class Administrador : Empleado
{
    [JsonInclude, JsonPropertyName("CodigosRespaldoHash")]
    private List<string> _codigosHash = new();

    [JsonInclude] public DateTime? AdvertenciasVistasHasta { get; private set; }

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

    // POLIMORFISMO: redefine (override) lo que hereda de Empleado.
    public override string Rol => "Administrador";
    public override bool EsAdministrador => true;
    public override bool PuedeVender => false;
    public override string MostrarInfo() => $"Administrador ({CodigosDisponibles} contraseñas de respaldo disponibles)";

    public int CodigosDisponibles => _codigosHash.Count;

    public bool VioEvento(DateTime fecha) => AdvertenciasVistasHasta is { } visto && fecha <= visto;

    public bool VioAviso(string claveAviso) => _avisosVistos.Contains(claveAviso);

    internal void MarcarAdvertenciasVistas(DateTime ahora, IEnumerable<string> avisosDeProductosActuales)
    {
        AdvertenciasVistasHasta = ahora;
        _avisosVistos = avisosDeProductosActuales.Distinct().ToList();
    }

    internal void ReemplazarCodigos(IReadOnlyList<string> codigos, IHasherContrasenas hasher) =>
        _codigosHash = codigos.Select(c => hasher.Hashear(CodigosRespaldo.Normalizar(c))).ToList();

    internal bool VerificarCodigo(string? codigo, IHasherContrasenas hasher)
    {
        var normalizado = CodigosRespaldo.Normalizar(codigo);
        return normalizado.Length > 0 && _codigosHash.Any(h => hasher.Verificar(normalizado, h));
    }
}
