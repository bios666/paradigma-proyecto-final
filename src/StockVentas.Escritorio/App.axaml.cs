using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using StockVentas.Escritorio.Soporte;
using StockVentas.Escritorio.ViewModels;
using StockVentas.Escritorio.Views;
using StockVentas.Infrastructure.Almacenamiento;
using StockVentas.Infrastructure.Rutas;

namespace StockVentas.Escritorio;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime escritorio)
            Arrancar(escritorio);

        base.OnFrameworkInitializationCompleted();
    }

    private static void Arrancar(IClassicDesktopStyleApplicationLifetime escritorio)
    {
        // Variable opcional para probar con otra carpeta de datos sin tocar los datos reales.
        var rutas = new RutasApp(Environment.GetEnvironmentVariable("STOCKVENTAS_DIR"));
        Registro.Configurar(rutas);

        BloqueoInstancia? bloqueo;
        try
        {
            bloqueo = BloqueoInstancia.Intentar(rutas);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Registro.Error(ex);
            MostrarAviso(escritorio, "No se puede iniciar",
                "No se pudo acceder a la carpeta donde se guardan los datos del sistema. Revisá que tengas permiso para escribir en ella.");
            return;
        }

        if (bloqueo == null)
        {
            MostrarAviso(escritorio, "El programa ya está abierto",
                "Ya hay otra ventana del sistema abierta. Usá esa ventana o cerrala antes de abrir una nueva.");
            return;
        }
        escritorio.Exit += (_, _) => bloqueo.Dispose();

        Contenedor contenedor;
        try
        {
            contenedor = new Contenedor(rutas);
        }
        catch (AlmacenamientoException ex)
        {
            Registro.Error(ex);
            escritorio.MainWindow = new ErrorArranqueWindow(rutas, ex);
            return;
        }

        if (!contenedor.EraPrimerUso)
        {
            try
            {
                contenedor.Respaldos.CrearRespaldoDiarioSiCorresponde();
            }
            catch (AlmacenamientoException ex)
            {
                Registro.Error(ex); // la copia automática no debe impedir trabajar
            }
        }

        var ventana = new MainWindow();
        var contexto = new ContextoApp(contenedor, new Dialogos(() => ventana), new Sesion(contenedor))
        {
            AbrirAdministracion = () => VentanaAdministracion.Abrir(contenedor)
        };
        var modelo = new MainWindowViewModel(contexto);
        ventana.DataContext = modelo;
        escritorio.MainWindow = ventana;
        modelo.Iniciar();
    }

    private static void MostrarAviso(IClassicDesktopStyleApplicationLifetime escritorio, string titulo, string mensaje)
    {
        var aviso = new DialogoMensajeWindow(titulo, mensaje, TipoDialogo.Error);
        aviso.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        escritorio.MainWindow = aviso;
    }
}
