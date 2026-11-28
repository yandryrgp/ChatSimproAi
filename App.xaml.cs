using ChatSimproAI.Configuration;
using ChatSimproAI.Presentation.Dialogs;
using ChatSimproAI.Presentation.Views;
using ChatSimproAI.Services;
using ChatSimproAI.ViewModels;
using SQLitePCL;
using System.IO;
using System.Windows;

namespace ChatSimproAI;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Batteries.Init();

        try
        {
            string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            AppSettings settings = AppSettings.Load(settingsPath);

            var aiService = new LMStudioService(
                settings.AI.BaseUrl,
                settings.AI.Model,
                settings.AI.Temperature);

            var conversationContext = new ConversationContextService();
            var documentService = new DocumentService();
            var skillService = new SkillService();
            var skillMatcher = new SkillMatcher();
            var documentPicker = new WpfDocumentPicker();

            var viewModel = new ChatViewModel(
                aiService,
                conversationContext,
                documentService,
                skillService,
                skillMatcher,
                documentPicker);

            var window = new MainWindow(viewModel);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.GetBaseException().Message,
                "Error al iniciar ChatSimproAI",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}