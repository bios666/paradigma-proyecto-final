using StockVentas.Escritorio.Soporte;

namespace StockVentas.Escritorio.ViewModels;

/// <summary>Configuración (administrador): recargos por pagar con tarjeta de crédito o QR, y copias de seguridad.</summary>
public partial class ConfiguracionViewModel : ViewModelBase
{
    public ObservableCollection<FilaCopia> Copias { get; } = new();

    [ObservableProperty] private string _recargoActual = string.Empty;
    [ObservableProperty] private string _nuevoRecargoTexto = string.Empty;   // tarjeta de crédito
    [ObservableProperty] private string _nuevoRecargoQrTexto = string.Empty;
    [ObservableProperty] private string? _mensajeOk;
    [ObservableProperty] private bool _hayCopias;
    [ObservableProperty] private string _carpetaCopias = string.Empty;

    public ConfiguracionViewModel(ContextoApp contexto) : base(contexto)
    {
        CarpetaCopias = $"Las copias se guardan en: {contexto.Servicios.Rutas.CarpetaRespaldos}";
        Actualizar();
    }

    private Comercio Comercio => Contexto.Servicios.Comercio;

    private void Actualizar()
    {
        RecargoActual = $"Ahora: tarjeta de crédito {Formato.NumeroEditable(Comercio.PorcentajeRecargoTarjeta)}% · " +
                        $"QR {Formato.NumeroEditable(Comercio.PorcentajeRecargoQR)}%. Débito y transferencia no tienen recargo.";
        NuevoRecargoTexto = Formato.NumeroEditable(Comercio.PorcentajeRecargoTarjeta);
        NuevoRecargoQrTexto = Formato.NumeroEditable(Comercio.PorcentajeRecargoQR);

        Copias.Clear();
        foreach (var copia in Comercio.ListarCopias(Contexto.Sesion.Usuario))
            Copias.Add(new FilaCopia(copia, Restaurar));
        HayCopias = Copias.Count > 0;
    }

    [RelayCommand]
    private async Task GuardarRecargoAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (!Entradas.TryMonto(NuevoRecargoTexto.Replace("%", string.Empty), out var credito) ||
            !Entradas.TryMonto(NuevoRecargoQrTexto.Replace("%", string.Empty), out var qr))
        {
            MensajeError = "Escribí cada recargo en porcentaje, con números (por ejemplo 10). Para no cobrar recargo, escribí 0.";
            return;
        }

        var admin = Contexto.Sesion.Usuario;
        Contexto.Servicios.Ejecutar(c =>
        {
            c.CambiarRecargo(admin, MedioPago.Tarjeta, credito);
            c.CambiarRecargo(admin, MedioPago.QR, qr);
        });
        MensajeOk = "Recargos guardados. Se aplican a las ventas nuevas.";
        Actualizar();
        await Task.CompletedTask;
    });

    [RelayCommand]
    private async Task HacerCopiaAsync() => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        var nombre = Comercio.CrearCopiaDeTurno(Contexto.Sesion.Usuario);
        MensajeOk = $"Se hizo la copia de seguridad «{nombre}».";
        Actualizar();
        await Task.CompletedTask;
    });

    private async Task Restaurar(FilaCopia fila) => await EjecutarAsync(async () =>
    {
        MensajeError = MensajeOk = null;
        if (Contexto.EsVentanaAdministracion)
        {
            await Contexto.Dialogos.Error("Restaurar una copia de seguridad",
                "Desde esta ventana no se puede restaurar una copia: reemplazaría los datos mientras el empleado sigue " +
                "trabajando en la otra ventana. Pedile que cierre su caja y su sesión, y entrá como administrador desde " +
                "«Inicio de Sesión».");
            return;
        }
        var confirmado = await Contexto.Dialogos.Confirmar("Restaurar una copia de seguridad",
            $"Vas a volver los datos a como estaban en la copia «{fila.Titulo}» ({fila.Detalle}).\n\n" +
            "Todo lo que se hizo después (ventas, cajas, productos, clientes) se reemplaza por lo de esa copia, y la " +
            "contraseña del administrador vuelve a ser la que tenía en ese momento. Antes se guarda una copia de cómo " +
            "está todo ahora, por si querés volver atrás.\n\n¿Restaurar?",
            "Sí, restaurar", "No", peligro: true);
        if (!confirmado) return;

        var usuario = Contexto.Sesion.Usuario;
        Contexto.Sesion.Carrito = null; // el carrito era del comercio anterior
        Contexto.Servicios.RestaurarCopia(usuario, fila.Nombre);

        await Contexto.Dialogos.Informar("Copia restaurada",
            $"Los datos volvieron a como estaban en «{fila.Titulo}» ({fila.Detalle}).");

        // Se vuelve a armar la sesión con los datos restaurados.
        var restaurado = Contexto.Sesion.Usuario;
        if (restaurado == null) Contexto.Navegador.CerrarSesion();
        else Contexto.Navegador.IniciarSesion(restaurado);
    });
}
