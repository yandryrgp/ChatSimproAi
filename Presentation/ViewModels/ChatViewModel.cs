using System.Diagnostics;

using ChatSimproAI.Application.Chat;
using ChatSimproAI.Application.Documents;
using ChatSimproAI.Models;
using ChatSimproAI.Services;
using ChatSimproAI.Presentation.State;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.IO;

namespace ChatSimproAI.ViewModels
{
    public partial class ChatViewModel : ObservableObject
    {
        private readonly LMStudioService _ai;
        private readonly ConversationContextService _context;
        private readonly DocumentService _documentService;
        private readonly SkillService _skillService;
        private readonly SkillMatcher _skillMatcher;
        private readonly IDocumentPicker _documentPicker;
        private readonly ChatContextBuilder _chatContextBuilder;
        private readonly DocumentChunker _documentChunker;
        private readonly DocumentSearchService _documentSearch;
        private readonly DatabaseAssistantService _databaseAssistant;

        private CancellationTokenSource? _generationCts;

        public ObservableCollection<Skill> Skills { get; } = new();

        public ObservableCollection<DocumentItem> AttachedDocuments { get; } = new();

        // Identifica la conversación para evitar que una
        // generación cancelada modifique el estado de otra.
        private int _conversationVersion;

        public ObservableCollection<Message> Messages =>
            _context.Messages;

        [ObservableProperty]
        private string inputText = string.Empty;

        public ObservableCollection<string> AutocompleteSuggestions { get; } = new();

        [ObservableProperty]
        private bool isAutocompleteOpen;

        [ObservableProperty]
        private string autocompleteTitle = string.Empty;

        [ObservableProperty]
        private Skill? selectedSkill;

        [ObservableProperty]
        private DocumentItem? selectedDocument;

        partial void OnInputTextChanged(string value)
        {
            UpdateAutocomplete(value);
        }

        private void UpdateAutocomplete(string value)
        {
            AutocompleteSuggestions.Clear();
            IsAutocompleteOpen = false;

            int skillStart = value.LastIndexOf("/skill ", StringComparison.OrdinalIgnoreCase);
            int docsStart = value.LastIndexOf("/docs ", StringComparison.OrdinalIgnoreCase);
            bool isSkill = skillStart > docsStart;
            int commandStart = isSkill ? skillStart : docsStart;
            if (commandStart < 0)
                return;

            if (commandStart > 0 && !char.IsWhiteSpace(value[commandStart - 1]))
                return;

            string command = isSkill ? "/skill " : "/docs ";
            string typed = value[(commandStart + command.Length)..];
            if (typed.Contains('\n') || typed.Contains('\r'))
                return;

            // Tras elegir una opción, el comando queda completo y deja de sugerir.
            IEnumerable<string> options = isSkill
                ? Skills.Where(skill => skill.IsEnabled).Select(skill => skill.Name)
                : AttachedDocuments.Select(document => document.FileName);

            if (options.Any(option =>
                typed.StartsWith(option + " ", StringComparison.OrdinalIgnoreCase)))
                return;

            var matches = options
                .Where(option => option.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(option => option, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (string match in matches)
                AutocompleteSuggestions.Add(match);

            if (matches.Count == 0)
                return;

            AutocompleteTitle = isSkill ? "SKILLS DISPONIBLES" : "DOCUMENTOS CARGADOS";
            IsAutocompleteOpen = true;
        }

        public void SelectAutocompleteSuggestion(string suggestion)
        {
            int skillStart = InputText.LastIndexOf("/skill ", StringComparison.OrdinalIgnoreCase);
            int docsStart = InputText.LastIndexOf("/docs ", StringComparison.OrdinalIgnoreCase);
            bool isSkill = skillStart > docsStart;
            int commandStart = isSkill ? skillStart : docsStart;
            if (commandStart < 0)
                return;

            string command = isSkill ? "/skill " : "/docs ";
            int valueStart = commandStart + command.Length;
            string remaining = InputText[valueStart..];
            int tokenEnd = remaining.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
            if (tokenEnd < 0)
                tokenEnd = remaining.Length;

            string prefix = InputText[..commandStart];
            string suffix = remaining[tokenEnd..];

            if (isSkill)
            {
                SelectedSkill = Skills.FirstOrDefault(item =>
                    item.IsEnabled && string.Equals(item.Name, suggestion, StringComparison.OrdinalIgnoreCase));
                SelectedDocument = null;
            }
            else
            {
                SelectedDocument = AttachedDocuments.FirstOrDefault(item =>
                    string.Equals(item.FileName, suggestion, StringComparison.OrdinalIgnoreCase));
                SelectedSkill = null;
            }

            if (prefix.Length > 0 && char.IsWhiteSpace(prefix[^1]))
                suffix = suffix.TrimStart();

            InputText = prefix + suffix;
            IsAutocompleteOpen = false;
            AutocompleteSuggestions.Clear();
        }

        [RelayCommand]
        private void ClearExplicitSelection()
        {
            SelectedSkill = null;
            SelectedDocument = null;
        }

        [ObservableProperty]
        private string status = "Iniciando conexión...";

        [ObservableProperty]
        private string folderPath = string.Empty;

        [ObservableProperty]
        private string folderStatus = string.Empty;

        [ObservableProperty]
        private bool isBusy;

        // Estados de conexión:
        // Connecting | Connected | Error
        [ObservableProperty]
        private string connectionState = "Connecting";

        // Estados de generación:
        // Idle | Generating | Stopping | Stopped | Error
        [ObservableProperty]
        private string generationState = "Idle";

        public ChatViewModel(
            LMStudioService ai,
            ConversationContextService context,
            DocumentService documentService,
            SkillService skillService,
            SkillMatcher skillMatcher,
            IDocumentPicker documentPicker,
            ChatContextBuilder chatContextBuilder,
            DocumentChunker documentChunker,
            DocumentSearchService documentSearch,
            DatabaseAssistantService databaseAssistant)
        {
            _ai = ai ?? throw new ArgumentNullException(nameof(ai));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _documentService = documentService ?? throw new ArgumentNullException(nameof(documentService));
            _skillService = skillService ?? throw new ArgumentNullException(nameof(skillService));
            _skillMatcher = skillMatcher ?? throw new ArgumentNullException(nameof(skillMatcher));
            _documentPicker = documentPicker ?? throw new ArgumentNullException(nameof(documentPicker));
            _chatContextBuilder = chatContextBuilder ?? throw new ArgumentNullException(nameof(chatContextBuilder));
            _documentChunker = documentChunker ?? throw new ArgumentNullException(nameof(documentChunker));
            _documentSearch = documentSearch ?? throw new ArgumentNullException(nameof(documentSearch));
            _databaseAssistant = databaseAssistant ?? throw new ArgumentNullException(nameof(databaseAssistant));
        }

        // ==========================================
        // ACTUALIZAR ESTADO DE LOS COMANDOS
        // ==========================================

        partial void OnIsBusyChanged(bool value)
        {
            StopCommand.NotifyCanExecuteChanged();
            RegenerateCommand.NotifyCanExecuteChanged();
        }

        // ==========================================
        // INICIALIZAR CONEXIÓN
        // ==========================================

        public async Task InitializeAsync()
        {
            ConnectionState = "Connecting";
            Status = "Conectando con LM Studio...";

            Skills.Clear();

            foreach (var skill in _skillService.GetSkills())
            {
                Skills.Add(skill);
            }

            try
            {
                await _ai.TestConnectionAsync();

                ConnectionState = "Connected";
                Status = $"Conectado · {_ai.Model}";
            }
            catch (Exception ex)
            {
                ConnectionState = "Error";
                Status = $"Error de conexión: {ex.GetBaseException().Message}";
            }
        }

        // ==========================================
        // ENVIAR MENSAJE
        // ==========================================

        [RelayCommand]
        private async Task SendAsync()
        {
            string question = InputText.Trim();

            if (string.IsNullOrWhiteSpace(question) || IsBusy)
                return;

            InputText = string.Empty;

            _context.AddMessage("user", question);

            RegenerateCommand.NotifyCanExecuteChanged();

            await GenerateResponseAsync();
        }

        // ==========================================
        // GENERAR RESPUESTA
        // ==========================================

        private async Task GenerateResponseAsync()
        {
            if (IsBusy)
                return;

            var cts = new CancellationTokenSource();

            _generationCts = cts;

            int currentVersion = _conversationVersion;


            IsBusy = true;
            GenerationState = "Generating";

            string currentStage = "Inicialización de la consulta";

            try
            {
                currentStage = "Consulta de fuentes de datos";
                Status = "Analizando la solicitud...";

                string rawQuestion = Messages.LastOrDefault(m => m.IsUser)?.Content ?? string.Empty;
                var explicitSelection = ResolveExplicitSelection(rawQuestion);
                string question = explicitSelection.Question;

                string? databaseAnswer = await _databaseAssistant.TryAnswerAsync(
                    question,
                    cts.Token);

                cts.Token.ThrowIfCancellationRequested();

                if (currentVersion != _conversationVersion)
                    return;

                if (databaseAnswer != null)
                {
                    _context.AddMessage("assistant", databaseAnswer);
                    GenerationState = "Idle";
                    Status = $"Consulta completada · {_ai.Model}";
                    return;
                }

                currentStage = "Selección de Skills";
                Status = "Generando respuesta...";
                var relevantSkills = _skillMatcher.FindRelevantSkills(question, Skills);
                if (explicitSelection.Skill != null &&
                    !relevantSkills.Any(skill => string.Equals(
                        skill.Name, explicitSelection.Skill.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    relevantSkills.Add(explicitSelection.Skill);
                }

                currentStage = "Búsqueda de fragmentos documentales";
                var documentContextItems = explicitSelection.Document != null
                    ? BuildSelectedDocumentContext(explicitSelection.Document)
                    : _documentSearch.Search(question, AttachedDocuments.ToList());

                currentStage = "Construcción del contexto";
                var history = Messages.Select(message => (message.Role, message.Content)).ToList();
                int lastUserIndex = history.FindLastIndex(message => message.Role == "user");
                if (lastUserIndex >= 0)
                    history[lastUserIndex] = ("user", question);

                var prompt = _chatContextBuilder.Build(
                    history,
                    relevantSkills,
                    documentContextItems,
                    AttachedDocuments.ToList());

                var currentUserMessage = Messages.LastOrDefault(message => message.IsUser);
                if (currentUserMessage != null)
                    currentUserMessage.UsedSkills = prompt.UsedSkillNames;

                currentStage = "Generación de respuesta en LM Studio";
                string answer = await _ai.SendAsync(
                    prompt.Messages,
                    cts.Token);

                cts.Token.ThrowIfCancellationRequested();

                // No insertar respuestas de una conversación anterior.
                if (currentVersion != _conversationVersion)
                    return;

                _context.AddMessage("assistant", answer);

                GenerationState = "Idle";
                Status = _ai.Model;
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                if (currentVersion == _conversationVersion)
                {
                    GenerationState = "Stopped";
                    Status = "Generación detenida";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ChatSimproAI [{currentStage}]\n{ex}");
                if (currentVersion == _conversationVersion)
                {
                    _context.AddMessage(
                        "assistant",
                        $"Error al generar respuesta ({currentStage}):\n{ex.GetBaseException().GetType().Name}: {ex.GetBaseException().Message}"
                    );

                    GenerationState = "Error";
                    Status = "Error al generar respuesta";
                }
            }
            finally
            {
                if (ReferenceEquals(_generationCts, cts))
                    _generationCts = null;

                cts.Dispose();

                IsBusy = false;
            }
        }


        private (string Question, Skill? Skill, DocumentItem? Document) ResolveExplicitSelection(string rawQuestion)
        {
            if (SelectedSkill != null && SelectedSkill.IsEnabled)
            {
                return (string.IsNullOrWhiteSpace(rawQuestion)
                    ? "Aplica el skill seleccionado y espera una instrucción concreta si es necesario."
                    : rawQuestion, SelectedSkill, null);
            }

            if (SelectedDocument != null)
            {
                return (string.IsNullOrWhiteSpace(rawQuestion)
                    ? "Consulta el documento seleccionado."
                    : rawQuestion, null, SelectedDocument);
            }

            foreach (var skill in Skills.Where(item => item.IsEnabled).OrderByDescending(item => item.Name.Length))
            {
                string prefix = "/skill " + skill.Name;
                if (rawQuestion.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    (rawQuestion.Length == prefix.Length || char.IsWhiteSpace(rawQuestion[prefix.Length])))
                {
                    string remaining = rawQuestion[prefix.Length..].Trim();
                    return (string.IsNullOrWhiteSpace(remaining)
                        ? "Aplica el skill seleccionado y espera una instrucción concreta si es necesario."
                        : remaining, skill, null);
                }
            }

            foreach (var document in AttachedDocuments.OrderByDescending(item => item.FileName.Length))
            {
                string prefix = "/docs " + document.FileName;
                if (rawQuestion.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    (rawQuestion.Length == prefix.Length || char.IsWhiteSpace(rawQuestion[prefix.Length])))
                {
                    string remaining = rawQuestion[prefix.Length..].Trim();
                    return (string.IsNullOrWhiteSpace(remaining)
                        ? "Consulta el documento seleccionado."
                        : remaining, null, document);
                }
            }

            return (rawQuestion, null, null);
        }

        private static IReadOnlyList<(string FileName, string Content)> BuildSelectedDocumentContext(
            DocumentItem document)
        {
            if (document.Status != "Listo" || document.Chunks.Count == 0)
                return Array.Empty<(string, string)>();

            const int maxCharacters = 9000;
            int usedCharacters = 0;
            var results = new List<(string FileName, string Content)>();

            foreach (var chunk in document.Chunks.OrderBy(item => item.Index))
            {
                int remaining = maxCharacters - usedCharacters;
                if (remaining <= 0)
                    break;

                string content = chunk.Content.Length > remaining
                    ? chunk.Content[..remaining]
                    : chunk.Content;

                string source = chunk.PageNumber is int page
                    ? $"{chunk.FileName} · página {page}"
                    : $"{chunk.FileName} · fragmento {chunk.Index}";

                results.Add((source, content));
                usedCharacters += content.Length;
            }

            return results;
        }

        // ==========================================
        // DETENER GENERACIÓN
        // ==========================================

        private bool CanStop()
        {
            return IsBusy && _generationCts != null;
        }

        [RelayCommand(CanExecute = nameof(CanStop))]
        private void Stop()
        {
            if (!IsBusy || _generationCts == null)
                return;

            GenerationState = "Stopping";
            Status = "Deteniendo generación...";

            _generationCts.Cancel();
        }

        // ==========================================
        // REGENERAR ÚLTIMA RESPUESTA
        // ==========================================

        private bool CanRegenerate()
        {
            return !IsBusy &&
                   Messages.Count > 0 &&
                   (Messages.Last().IsUser ||
                    Messages.Last().Role == "assistant") &&
                   Messages.Any(m => m.IsUser);
        }

        [RelayCommand(CanExecute = nameof(CanRegenerate))]
        private async Task RegenerateAsync()
        {
            if (!CanRegenerate())
                return;

            if (Messages.Last().Role == "assistant")
            {
                Messages.RemoveAt(Messages.Count - 1);
            }

            RegenerateCommand.NotifyCanExecuteChanged();

            await GenerateResponseAsync();
        }

        // ==========================================
        // NUEVA CONVERSACIÓN
        // ==========================================

        [RelayCommand]
        private void NewChat()
        {
            // Invalidar cualquier generación anterior.
            _conversationVersion++;

            _generationCts?.Cancel();

            _context.Clear();

            AttachedDocuments.Clear();
            SelectedSkill = null;
            SelectedDocument = null;
            IsAutocompleteOpen = false;
            AutocompleteSuggestions.Clear();

            InputText = string.Empty;

            GenerationState = "Idle";
            Status = $"Nueva conversación · {_ai.Model}";

            RegenerateCommand.NotifyCanExecuteChanged();
        }


        [RelayCommand]
        private async Task AddDocumentAsync()
        {
            foreach (string filePath in _documentPicker.PickDocuments())
            {
                if (AttachedDocuments.Any(d =>
                    string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var document = new DocumentItem
                {
                    FileName = Path.GetFileName(filePath),
                    FilePath = filePath,
                    Extension = Path.GetExtension(filePath),
                    Status = "Procesando"
                };

                AttachedDocuments.Add(document);

                try
                {
                    document.Content = await _documentService.ExtractTextAsync(filePath);
                    document.Chunks = _documentChunker
                        .CreateChunks(document.Id, document.FileName, document.Content)
                        .ToList();
                    document.Status = string.IsNullOrWhiteSpace(document.Content)
                        ? "Sin texto extraíble"
                        : document.Chunks.Count == 0
                            ? "Sin fragmentos indexables"
                            : "Listo";
                    OnPropertyChanged(nameof(AttachedDocuments));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"ChatSimproAI [Extracción de documento: {filePath}]\n{ex}");
                    document.Status = "Error: " + ex.GetBaseException().GetType().Name + " - " + ex.GetBaseException().Message;
                }
            }
        }

        [RelayCommand]
        private async Task AddFolderAsync()
        {
            string? selectedFolder = _documentPicker.PickFolder();
            if (string.IsNullOrWhiteSpace(selectedFolder))
                return;

            FolderPath = selectedFolder;
            FolderStatus = "Explorando carpeta...";

            // Reemplazar únicamente los documentos procedentes de la carpeta anterior.
            foreach (var previous in AttachedDocuments.Where(d => d.IsFolderDocument).ToList())
                AttachedDocuments.Remove(previous);

            if (SelectedDocument?.IsFolderDocument == true)
                SelectedDocument = null;

            try
            {
                var files = _documentService.GetSupportedFiles(selectedFolder);
                if (files.Count == 0)
                {
                    FolderStatus = "No se encontraron archivos PDF, DOCX o TXT.";
                    return;
                }

                int processed = 0;
                foreach (string filePath in files)
                {
                    if (AttachedDocuments.Any(d =>
                        string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        processed++;
                        continue;
                    }

                    var document = new DocumentItem
                    {
                        FileName = Path.GetFileName(filePath),
                        FilePath = filePath,
                        Extension = Path.GetExtension(filePath),
                        IsFolderDocument = true,
                        Status = "Procesando"
                    };

                    AttachedDocuments.Add(document);

                    try
                    {
                        document.Content = await _documentService.ExtractTextAsync(filePath);
                        document.Chunks = _documentChunker
                            .CreateChunks(document.Id, document.FileName, document.Content)
                            .ToList();
                        document.Status = string.IsNullOrWhiteSpace(document.Content)
                            ? "Sin texto extraíble"
                            : document.Chunks.Count == 0
                                ? "Sin fragmentos indexables"
                                : "Listo";
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"ChatSimproAI [Indexación de carpeta: {filePath}]\\n{ex}");
                        document.Status = "Error: " + ex.GetBaseException().GetType().Name +
                            " - " + ex.GetBaseException().Message;
                    }

                    processed++;
                    int readySoFar = files.Count(path => AttachedDocuments.Any(d =>
                        string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase) &&
                        d.Status == "Listo"));
                    FolderStatus = $"Indexando {processed}/{files.Count} archivos · " +
                        $"{readySoFar} disponibles";
                    OnPropertyChanged(nameof(AttachedDocuments));
                }

                int ready = files.Count(path => AttachedDocuments.Any(d =>
                    string.Equals(d.FilePath, path, StringComparison.OrdinalIgnoreCase) &&
                    d.Status == "Listo"));
                FolderStatus = $"Carpeta indexada · {ready} de {files.Count} documentos disponibles";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ChatSimproAI [Exploración de carpeta: {selectedFolder}]\\n{ex}");
                FolderStatus = "Error al explorar carpeta: " + ex.GetBaseException().Message;
            }
        }

        [RelayCommand]
        private void RemoveDocument(DocumentItem? document)
        {
            if (document == null)
                return;

            AttachedDocuments.Remove(document);

            if (ReferenceEquals(SelectedDocument, document))
                SelectedDocument = null;
        }

    }
}
