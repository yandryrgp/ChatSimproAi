using ChatSimproAI.Application.Documents;
using ChatSimproAI.Application.Chat;
using ChatSimproAI.Application.Exporting;
using ChatSimproAI.Configuration;
using ChatSimproAI.Infrastructure.DataSources;
using ChatSimproAI.Presentation.Dialogs;
using ChatSimproAI.Presentation.State;
using ChatSimproAI.Presentation.Views;
using ChatSimproAI.Services;
using ChatSimproAI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using SQLitePCL;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace ChatSimproAI;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;

    public App()
    {
        // Registrar los eventos de dominio lo antes posible para capturar
        // excepciones que ocurran fuera del ciclo normal de WPF.
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        base.OnStartup(e);
        Batteries.Init();

        try
        {
            string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            AppSettings settings = AppSettings.Load(settingsPath);

            var services = new ServiceCollection();

            services.AddSingleton(settings);
            services.AddSingleton<LMStudioService>(_ =>
                new LMStudioService(
                    settings.AI.BaseUrl,
                    settings.AI.Temperature));
            services.AddSingleton<ConversationContextService>();
            services.AddSingleton<ChatContextBuilder>();
            services.AddSingleton<DatabaseAssistantService>();
            services.AddSingleton<ConversationPdfExporter>();
            services.AddSingleton<DocumentMarkdownConverter>();
            services.AddSingleton<DocumentService>();
            services.AddSingleton<DocumentChunker>();
            services.AddSingleton<DocumentSearchService>();
            services.AddSingleton<SkillService>();
            services.AddSingleton<SkillSelector>();
            services.AddSingleton<IDocumentPicker, WpfDocumentPicker>();
            services.AddSingleton<DatabaseConnectorFactory>();
            services.AddSingleton<DatabaseManager>();
            services.AddSingleton<DatabaseSchemaCatalog>();
            services.AddSingleton<DatabaseValueCatalog>();
            services.AddSingleton<ChatViewModel>();
            services.AddSingleton<MainWindow>();

            _serviceProvider = services.BuildServiceProvider();

            var window = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            CrashLogger.Write("Error durante el inicio de Simpro Nexus AI", ex);
            MessageBox.Show(
                ex.GetBaseException().Message +
                Environment.NewLine + Environment.NewLine +
                "Se ha guardado un informe del error en:" +
                Environment.NewLine + CrashLogger.LogDirectory,
                "Error al iniciar Simpro Nexus AI",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private static void OnDispatcherUnhandledException(
        object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        CrashLogger.Write("Excepción no controlada en el hilo de interfaz WPF", e.Exception);

        // No se marca como controlada: continuar con una interfaz que ha
        // sufrido una excepción no controlada puede dejar el estado inconsistente.
    }

    private static void OnUnhandledException(
        object sender,
        UnhandledExceptionEventArgs e)
    {
        string message = e.ExceptionObject is Exception exception
            ? exception.ToString()
            : e.ExceptionObject?.ToString() ?? "No se proporcionó información de la excepción.";

        CrashLogger.Write(
            e.IsTerminating
                ? "Excepción no controlada: el proceso va a terminar"
                : "Excepción no controlada del dominio de aplicación",
            message);
    }

    private static void OnUnobservedTaskException(
        object? sender,
        UnobservedTaskExceptionEventArgs e)
    {
        CrashLogger.Write("Excepción no observada en una tarea asíncrona", e.Exception);
        e.SetObserved();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}

/// <summary>
/// Registro de errores de diagnóstico. Es independiente de la ventana y de
/// los servicios de la aplicación para poder utilizarse durante el arranque
/// y cuando ocurre una excepción global.
/// </summary>
internal static class CrashLogger
{
    private static readonly object SyncRoot = new();

    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SimproNexusAI",
        "Logs");

    public static void Write(string context, Exception exception)
    {
        Write(context, exception.ToString());
    }

    public static void Write(string context, string details)
    {
        try
        {
            string directory = LogDirectory;
            Directory.CreateDirectory(directory);

            string filePath = Path.Combine(
                directory,
                $"error-{DateTime.Now:yyyy-MM-dd}.log");

            var report = new StringBuilder();
            report.AppendLine();
            report.AppendLine(new string('=', 100));
            report.AppendLine($"Fecha local: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff zzz}");
            report.AppendLine($"Fecha UTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff}Z");
            report.AppendLine($"Contexto: {context}");
            report.AppendLine($"Aplicación: Simpro Nexus AI");
            report.AppendLine($"Versión: {System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "Desconocida"}");
            report.AppendLine($"Sistema operativo: {Environment.OSVersion}");
            report.AppendLine($"Framework: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
            report.AppendLine($"Arquitectura del proceso: {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
            report.AppendLine($"Proceso: {Environment.ProcessPath ?? "Desconocido"}");
            report.AppendLine($"PID: {Environment.ProcessId}");
            report.AppendLine($"Directorio de trabajo: {Environment.CurrentDirectory}");
            report.AppendLine();
            report.AppendLine("DETALLE DEL ERROR");
            report.AppendLine(details);
            report.AppendLine();
            report.AppendLine("PILA DE EJECUCIÓN ACTUAL");
            report.AppendLine(Environment.StackTrace);
            report.AppendLine(new string('=', 100));

            lock (SyncRoot)
            {
                File.AppendAllText(filePath, report.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // El sistema de registro nunca debe provocar una segunda excepción.
            // Si LocalAppData no está disponible, se intenta guardar en TEMP.
            try
            {
                string fallback = Path.Combine(
                    Path.GetTempPath(),
                    $"SimproNexusAI-error-{DateTime.Now:yyyyMMdd-HHmmss}.log");

                File.WriteAllText(
                    fallback,
                    $"Error al escribir el registro principal.{Environment.NewLine}" +
                    $"Contexto: {context}{Environment.NewLine}{details}",
                    Encoding.UTF8);
            }
            catch
            {
                // No existe una ubicación de escritura disponible.
            }
        }
    }
}
