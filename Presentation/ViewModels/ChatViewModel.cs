using ChatSimproAI.Application.Chat;
using ChatSimproAI.Application.Documents;
using ChatSimproAI.Models;
using ChatSimproAI.Presentation.State;
using ChatSimproAI.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;

namespace ChatSimproAI.ViewModels
{
    public partial class ChatViewModel : ObservableObject
    {
        private readonly LMStudioService _ai;
        private readonly ConversationContextService _context;
        private readonly DocumentService _documentService;
        private readonly SkillService _skillService;
        private readonly SkillSelector _skillSelector;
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

        public ObservableCollection<AutocompleteSuggestion> AutocompleteSuggestions { get; } = new();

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

            int tokenStart = value.LastIndexOfAny(new[] { ' ', '\t', '\r', '\n' }) + 1;
            string trailingToken = value[tokenStart..];

            bool exactSkillCommand = trailingToken.Equals("/skill", StringComparison.OrdinalIgnoreCase);
            bool exactDocsCommand = trailingToken.Equals("/docs", StringComparison.OrdinalIgnoreCase);
            if (exactSkillCommand || exactDocsCommand)
            {
                bool skillCommand = exactSkillCommand;
                IEnumerable<AutocompleteSuggestion> directOptions = skillCommand
                    ? Skills.Where(skill => skill.IsEnabled).Select(skill => new AutocompleteSuggestion
                    {
                        Name = skill.Name,
                        Description = string.IsNullOrWhiteSpace(skill.Description)
                            ? "Instrucciones especializadas para esta tarea."
                            : skill.Description
                    })
                    : AttachedDocuments.Select(document => new AutocompleteSuggestion
                    {
                        Name = document.FileName,
                        Description = $"{document.Extension.TrimStart('.').ToUpperInvariant()} · Consultar este documento"
                    });

                foreach (var option in directOptions
                    .GroupBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First())
                    .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase))
                    AutocompleteSuggestions.Add(option);

                if (AutocompleteSuggestions.Count > 0)
                {
                    AutocompleteTitle = skillCommand ? "SKILLS DISPONIBLES" : "DOCUMENTOS CARGADOS";
                    IsAutocompleteOpen = true;
                }
                return;
            }

            // Los comandos parciales (/sk, /do, /db) muestran nombre y finalidad.
            if (trailingToken.StartsWith("/", StringComparison.Ordinal) &&
                (tokenStart == 0 || char.IsWhiteSpace(value[tokenStart - 1])))
            {
                var commands = new[]
                {
                    new AutocompleteSuggestion { Name = "skill", Description = "Activa instrucciones especializadas para una tarea." },
                    new AutocompleteSuggestion { Name = "docs", Description = "Selecciona un documento cargado para consultarlo." },
                    new AutocompleteSuggestion { Name = "db", Description = "Consulta información directamente en las bases de datos conectadas." }
                };

                foreach (var commandOption in commands.Where(option =>
                    option.Name.StartsWith(trailingToken[1..], StringComparison.OrdinalIgnoreCase)))
                    AutocompleteSuggestions.Add(commandOption);

                if (AutocompleteSuggestions.Count > 0)
                {
                    AutocompleteTitle = "COMANDOS";
                    IsAutocompleteOpen = true;
                    return;
                }
            }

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

            IEnumerable<AutocompleteSuggestion> options = isSkill
                ? Skills.Where(skill => skill.IsEnabled).Select(skill => new AutocompleteSuggestion
                {
                    Name = skill.Name,
                    Description = string.IsNullOrWhiteSpace(skill.Description)
                        ? "Instrucciones especializadas para esta tarea."
                        : skill.Description
                })
                : AttachedDocuments.Select(document => new AutocompleteSuggestion
                {
                    Name = document.FileName,
                    Description = $"{document.Extension.TrimStart('.').ToUpperInvariant()} · Consultar este documento"
                });

            if (options.Any(option =>
                typed.StartsWith(option.Name + " ", StringComparison.OrdinalIgnoreCase)))
                return;

            var matches = options
                .Where(option => option.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                .GroupBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var match in matches)
                AutocompleteSuggestions.Add(match);

            if (matches.Count == 0)
                return;

            AutocompleteTitle = isSkill ? "SKILLS DISPONIBLES" : "DOCUMENTOS CARGADOS";
            IsAutocompleteOpen = true;
        }

        public void SelectAutocompleteSuggestion(AutocompleteSuggestion suggestion)
        {
            if (suggestion is null || string.IsNullOrWhiteSpace(suggestion.Name))
                return;

            string suggestionName = suggestion.Name;
            int skillStart = InputText.LastIndexOf("/skill ", StringComparison.OrdinalIgnoreCase);
            int docsStart = InputText.LastIndexOf("/docs ", StringComparison.OrdinalIgnoreCase);
            int tokenStart = InputText.LastIndexOfAny(new[] { ' ', '\t', '\r', '\n' }) + 1;
            string trailingToken = InputText[tokenStart..];
            bool exactSkillCommand = trailingToken.Equals("/skill", StringComparison.OrdinalIgnoreCase);
            bool exactDocsCommand = trailingToken.Equals("/docs", StringComparison.OrdinalIgnoreCase);
            string prefix;

            if (skillStart < 0 && docsStart < 0 && !exactSkillCommand && !exactDocsCommand &&
                new[] { "skill", "docs", "db" }.Contains(suggestionName, StringComparer.OrdinalIgnoreCase))
            {
                prefix = InputText[..tokenStart];
                InputText = prefix + "/" + suggestionName.ToLowerInvariant() + " ";
                IsAutocompleteOpen = false;
                AutocompleteSuggestions.Clear();
                return;
            }

            bool isSkill = exactSkillCommand || (!exactDocsCommand && skillStart > docsStart);
            int commandStart = exactSkillCommand || exactDocsCommand
                ? tokenStart
                : isSkill ? skillStart : docsStart;
            if (commandStart < 0)
                return;

            string command = isSkill ? "/skill " : "/docs ";
            int valueStart = commandStart + (exactSkillCommand || exactDocsCommand
                ? trailingToken.Length
                : command.Length);
            string remaining = InputText[valueStart..];
            int tokenEnd = remaining.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
            if (tokenEnd < 0)
                tokenEnd = remaining.Length;

            prefix = InputText[..commandStart];
            string suffix = remaining[tokenEnd..];

            if (prefix.Length > 0 && !char.IsWhiteSpace(prefix[^1]))
                prefix += " ";

            string selectedCommand = command + suggestionName + " ";
            InputText = prefix + selectedCommand + suffix.TrimStart();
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

        [ObservableProperty]
        private string activityMessage = string.Empty;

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
            SkillSelector skillSelector,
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
            _skillSelector = skillSelector ?? throw new ArgumentNullException(nameof(skillSelector));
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
            // Mostrar un mensaje de bienvenida al abrir una conversación nueva.
            if (Messages.Count == 0)
            {
                _context.AddMessage(
                    "assistant",
                    "¡Hola! Bienvenido a ChatSimproAI.\n\nEstoy aquí para ayudarte en tu labor educativa. ¿Qué necesitas hacer hoy?\n\nPuedo ayudarte a revisar el rendimiento académico, analizar resultados, identificar dificultades de aprendizaje, preparar informes y organizar información de tus estudiantes.");
            }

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

            // Presentación limpia en la burbuja: el contenido original conserva
            // /skill y /docs para el procesamiento, historial y recuperación.
            var displaySelection = ResolveExplicitSelection(question);
            bool hasDatabaseCommand = DatabaseQuestionRouter.TryExtractDatabaseCommand(
                displaySelection.Question, out string displayQuestion);
            if (!hasDatabaseCommand)
                displayQuestion = displaySelection.Question;

            var userMessage = Messages.LastOrDefault(message => message.IsUser);
            if (userMessage != null)
            {
                userMessage.DisplayContent = displaySelection.Document != null
                    ? $"({displaySelection.Document.FileName}) {displayQuestion}"
                    : displayQuestion;
            }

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
            ActivityMessage = "Analizando la consulta...";

            string currentStage = "Inicialización de la consulta";

            try
            {
                currentStage = "Consulta de fuentes de datos";
                Status = "Analizando la solicitud...";
                ActivityMessage = "Analizando la solicitud...";

                string rawQuestion = Messages.LastOrDefault(m => m.IsUser)?.Content ?? string.Empty;
                var explicitSelection = ResolveExplicitSelection(rawQuestion);
                bool forceDatabase = DatabaseQuestionRouter.TryExtractDatabaseCommand(
                    explicitSelection.Question, out string databaseQuestion);
                string question = forceDatabase ? databaseQuestion : explicitSelection.Question;

                // /db fuerza el flujo SQL; /docs mantiene prioridad y aísla la consulta
                // documental cuando se selecciona explícitamente un archivo.
                var databaseUsedSkills = new List<string>();
                string? databaseAnswer = explicitSelection.Document == null
                    ? await _databaseAssistant.TryAnswerAsync(
                        question,
                        forceDatabase: forceDatabase,
                        explicitlySelectedSkill: explicitSelection.Skill,
                        cancellationToken: cts.Token,
                        onProgress: message =>
                        {
                            Status = message;
                            ActivityMessage = message;
                        },
                        onSkillsSelected: names => databaseUsedSkills = names.ToList())
                    : null;

                cts.Token.ThrowIfCancellationRequested();

                if (currentVersion != _conversationVersion)
                    return;

                if (databaseAnswer != null)
                {
                    _context.AddMessage("assistant", databaseAnswer, databaseUsedSkills);
                    GenerationState = "Idle";
                    Status = $"Consulta completada · {_ai.Model}";
                    return;
                }

                currentStage = "Selección de Skills";
                Status = "Analizando instrucciones y Skills...";
                ActivityMessage = "Analizando instrucciones y Skills...";
                var relevantSkills = _skillSelector.Select(question, Skills);
                if (explicitSelection.Skill != null &&
                    !relevantSkills.Any(skill => string.Equals(
                        skill.Name, explicitSelection.Skill.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    relevantSkills.Add(explicitSelection.Skill);
                }

                currentStage = "Búsqueda de fragmentos documentales";
                ActivityMessage = explicitSelection.Document != null || AttachedDocuments.Count > 0
                    ? "Procesando documentos..."
                    : "Preparando contexto...";
                var documentContextItems = explicitSelection.Document != null
                    ? BuildSelectedDocumentContext(explicitSelection.Document)
                    : _documentSearch.Search(question, AttachedDocuments.ToList());

                currentStage = "Construcción del contexto";
                ActivityMessage = "Preparando contexto para el modelo...";
                var history = Messages.Select(message => (message.Role, message.Content)).ToList();
                int lastUserIndex = history.FindLastIndex(message => message.Role == "user");
                if (lastUserIndex >= 0)
                    history[lastUserIndex] = ("user", question);

                // El inventario enviado al prompt también se limita al documento
                // seleccionado; así el modelo no recibe nombres ni metadatos de otros archivos.
                var documentsInScope = explicitSelection.Document != null
                    ? new List<DocumentItem> { explicitSelection.Document }
                    : AttachedDocuments.ToList();

                var prompt = _chatContextBuilder.Build(
                    history,
                    relevantSkills,
                    documentContextItems,
                    documentsInScope);

                currentStage = "Generación de respuesta en LM Studio";
                ActivityMessage = "Generando respuesta...";
                string answer = await _ai.SendAsync(
                    prompt.Messages,
                    cts.Token);

                cts.Token.ThrowIfCancellationRequested();

                // No insertar respuestas de una conversación anterior.
                if (currentVersion != _conversationVersion)
                    return;

                _context.AddMessage("assistant", answer, prompt.UsedSkillNames);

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
                        "Lo siento, no pude generar una respuesta en este momento. " +
                        "Por favor, inténtalo nuevamente. Si el problema persiste, contacta con el administrador."
                    );

                    GenerationState = "Error";
                    Status = "No se pudo generar la respuesta";
                }
            }
            finally
            {
                if (ReferenceEquals(_generationCts, cts))
                    _generationCts = null;

                cts.Dispose();

                IsBusy = false;
                ActivityMessage = string.Empty;
            }
        }


        private (string Question, Skill? Skill, DocumentItem? Document) ResolveExplicitSelection(string rawQuestion)
        {
            string question = rawQuestion;
            Skill? selectedSkill = null;
            DocumentItem? selectedDocument = null;

            // Reconocer las directivas en cualquier posición y permitir usar
            // /skill y /docs simultáneamente en un mismo mensaje.
            foreach (var skill in Skills.Where(item => item.IsEnabled)
                         .OrderByDescending(item => item.Name.Length))
            {
                string directive = "/skill " + skill.Name;
                int index = question.IndexOf(directive, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    continue;

                int end = index + directive.Length;
                if (end < question.Length && !char.IsWhiteSpace(question[end]))
                    continue;

                selectedSkill = skill;
                question = question.Remove(index, directive.Length);
                break;
            }

            foreach (var document in AttachedDocuments
                         .OrderByDescending(item => item.FileName.Length))
            {
                string directive = "/docs " + document.FileName;
                int index = question.IndexOf(directive, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    continue;

                int end = index + directive.Length;
                if (end < question.Length && !char.IsWhiteSpace(question[end]))
                    continue;

                selectedDocument = document;
                question = question.Remove(index, directive.Length);
                break;
            }

            question = string.Join(" ", question.Split(
                new[] { ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries));

            return (question, selectedSkill, selectedDocument);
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

                if (!string.IsNullOrWhiteSpace(chunk.SectionPath))
                    source += $" · {chunk.SectionPath}";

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
            var selectedFiles = _documentPicker.PickDocuments();
            if (selectedFiles.Count == 0)
                return;

            ActivityMessage = "Procesando documentos...";
            foreach (string filePath in selectedFiles)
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
                    document.Content = await _documentService.ExtractMarkdownAsync(filePath);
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

            ActivityMessage = string.Empty;
        }

        [RelayCommand]
        private async Task AddFolderAsync()
        {
            string? selectedFolder = _documentPicker.PickFolder();
            if (string.IsNullOrWhiteSpace(selectedFolder))
                return;

            FolderPath = selectedFolder;
            FolderStatus = "Explorando carpeta...";
            ActivityMessage = "Procesando documentos de la carpeta...";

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
                        document.Content = await _documentService.ExtractMarkdownAsync(filePath);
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
                    ActivityMessage = $"Procesando documentos · {processed}/{files.Count}";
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
            finally
            {
                ActivityMessage = string.Empty;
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


        public void ExportSkills(string outputPath, string password)
        {
            _skillService.ExportPortable(outputPath, password);
        }

        public int ImportSkills(string packagePath, string password)
        {
            int imported = _skillService.ImportPortable(packagePath, password);
            Skills.Clear();
            foreach (Skill skill in _skillService.GetSkills())
                Skills.Add(skill);
            return imported;
        }


    }
}
