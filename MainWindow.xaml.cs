
using ChatSimproAI.Services;
using ChatSimproAI.Services.DataSources;
using ChatSimproAI.ViewModels;
using Microsoft.Data.Sqlite;
using System.Collections.Specialized;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ChatSimproAI
{
    public partial class MainWindow : Window
    {
        private readonly ChatViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();

            ProbarSQLiteAsync();

            string baseUrl = "http://127.0.0.1:1234/v1";
            string model = "";
            double temperature = 0.2;

            string configPath = Path.Combine(
                AppContext.BaseDirectory,
                "appsettings.json");

            if (File.Exists(configPath))
            {
                using var json = JsonDocument.Parse(
                    File.ReadAllText(configPath));

                var aiConfig = json.RootElement.GetProperty("AI");

                baseUrl = aiConfig.GetProperty("BaseUrl")
                    .GetString() ?? baseUrl;

                model = aiConfig.GetProperty("Model")
                    .GetString() ?? "";

                if (aiConfig.TryGetProperty(
                    "Temperature", out var temp))
                {
                    temperature = temp.GetDouble();
                }
            }

            var ai = new LMStudioService(
                baseUrl,
                model,
                temperature);

            var context = new ConversationContextService();

            _viewModel = new ChatViewModel(ai, context);

            DataContext = _viewModel;

            //
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;

            // Detectar nuevos mensajes
            _viewModel.Messages.CollectionChanged +=
                Messages_CollectionChanged;

            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            await _viewModel.InitializeAsync();

            MessageInput.Focus();
        }

        // SCROLL AUTOMÁTICO
        private void Messages_CollectionChanged(
            object? sender,
            NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add ||
                e.Action == NotifyCollectionChangedAction.Reset)
            {
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Loaded,
                    new Action(() =>
                    {
                        ChatScrollViewer.ScrollToEnd();
                    }));
            }
        }

        private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatViewModel.IsBusy))
            {
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Loaded,
                    new Action(() =>
                    {
                        ChatScrollViewer.ScrollToEnd();
                    }));
            }
        }

        // ENTER ENVÍA / SHIFT + ENTER SALTO DE LÍNEA
        private void MessageInput_PreviewKeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (e.Key == Key.Enter &&
                Keyboard.Modifiers != ModifierKeys.Shift)
            {
                e.Handled = true;

                if (_viewModel.SendCommand.CanExecute(null))
                {
                    _viewModel.SendCommand.Execute(null);
                }
            }
        }
        private async Task ProbarSQLiteAsync()
        {
            try
            {
                string ruta = Path.Combine(
                    "D:\\Proyectos\\BROA\\src",
                    "surgerysim.db");

                string connectionString =
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = ruta,
                        Mode = SqliteOpenMode.ReadOnly
                    }.ToString();

                var connector = new SQLiteConnector();

                await using var connection =
                    connector.CreateConnection(connectionString);

                await connection.OpenAsync();

                var schema = await connector.DiscoverSchemaAsync(connection);

                StringBuilder resultado = new();

                resultado.AppendLine("CONEXIÓN SQLITE CORRECTA");
                resultado.AppendLine($"Base de datos: {schema.DatabaseName}");
                resultado.AppendLine($"Proveedor: {schema.Provider}");
                resultado.AppendLine();

                foreach (var table in schema.Tables)
                {
                    resultado.AppendLine(
                        $"{table.Type}: {table.Name}");

                    foreach (var column in table.Columns)
                    {
                        resultado.AppendLine(
                            $"   - {column.Name} | " +
                            $"{column.DataType} | " +
                            $"PK: {column.IsPrimaryKey} | " +
                            $"Nullable: {column.IsNullable}");
                    }

                    resultado.AppendLine();
                }

                MessageBox.Show(
                    resultado.ToString(),
                    "Prueba SQLite",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "Error SQLite",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
