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
using System.Windows;

namespace ChatSimproAI;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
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
                    settings.AI.Model,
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
            MessageBox.Show(
                ex.GetBaseException().Message,
                "Error al iniciar Simpro Nexus AI",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
