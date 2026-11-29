using ChatSimproAI.Application.Exporting;
using ChatSimproAI.ViewModels;
using Microsoft.Win32;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;
using Image = System.Windows.Controls.Image;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using PasswordBox = System.Windows.Controls.PasswordBox;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ChatSimproAI.Presentation.Views;

public partial class MainWindow : Window
{
    private readonly ChatViewModel _viewModel;
    private readonly ConversationPdfExporter _pdfExporter;

    public MainWindow(ChatViewModel viewModel, ConversationPdfExporter pdfExporter)
    {
        InitializeComponent();
        ApplyWindowIcon();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _pdfExporter = pdfExporter ?? throw new ArgumentNullException(nameof(pdfExporter));
        DataContext = _viewModel;

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.Messages.CollectionChanged += Messages_CollectionChanged;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    private bool _isSidebarCollapsed;
    private bool _skillTransferActionsUnlocked;

    private void SidebarToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarCollapsed = !_isSidebarCollapsed;

        // Resolver los elementos por nombre evita depender de los campos generados por XAML.
        var rootGrid = (Grid)Content;
        var sidebarColumn = rootGrid.ColumnDefinitions[0];
        var sidebarPanel = (Border)FindName("SidebarPanel");
        var brandDetails = (StackPanel)FindName("SidebarBrandDetails");
        var brandLogo = (Image)FindName("SidebarLogo");
        var brandTitle = (TextBlock)FindName("SidebarBrandTitle");
        var brandSubtitle = (TextBlock)FindName("SidebarBrandSubtitle");
        var workspaceTitle = (TextBlock)FindName("WorkspaceTitle");
        var conversationLabel = (TextBlock)FindName("ConversationLabel");
        var workspaceNavItem = (Border)FindName("WorkspaceNavItem");
        var conversationIcon = (SymbolIcon)FindName("ConversationIcon");
        var sidebarToggleIcon = (SymbolIcon)FindName("SidebarToggleIcon");
        var newChatIcon = (SymbolIcon)FindName("NewChatIcon");
        var newChatLabel = (TextBlock)FindName("NewChatLabel");
        var helpCard = (Border)FindName("SidebarHelpCard");
        var statusCard = (Border)FindName("SidebarStatusCard");
        var newChatButton = (Button)FindName("NewChatButton");
        var toggleButton = (Button)FindName("SidebarToggleButton");
        var skillExportButton = (Button)FindName("SkillExportButton");
        var skillImportButton = (Button)FindName("SkillImportButton");
        var navGrid = (Grid)workspaceNavItem.Child;
        var navAccent = (Border)navGrid.Children[0];

        sidebarColumn.Width = new GridLength(_isSidebarCollapsed ? 76 : 255);
        sidebarPanel.Padding = _isSidebarCollapsed
            ? new Thickness(10, 18, 10, 14)
            : new Thickness(20, 22, 20, 22);
        sidebarPanel.Margin = new Thickness(0, 0, 10, 0);

        brandDetails.Margin = _isSidebarCollapsed
            ? new Thickness(0, 48, 0, 24)
            : new Thickness(0, 42, 0, 30);
        brandLogo.Width = _isSidebarCollapsed ? 42 : 58;
        brandLogo.Height = _isSidebarCollapsed ? 42 : 58;
        brandLogo.HorizontalAlignment = _isSidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        brandTitle.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        brandSubtitle.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

        workspaceTitle.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        conversationLabel.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        workspaceNavItem.Width = _isSidebarCollapsed ? 48 : double.NaN;
        workspaceNavItem.Height = _isSidebarCollapsed ? 48 : double.NaN;
        workspaceNavItem.HorizontalAlignment = _isSidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        workspaceNavItem.Padding = _isSidebarCollapsed
            ? new Thickness(0)
            : new Thickness(12, 13, 12, 13);
        navAccent.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        navGrid.ColumnDefinitions[0].Width = _isSidebarCollapsed ? new GridLength(0) : new GridLength(4);
        navGrid.ColumnDefinitions[1].Width = _isSidebarCollapsed ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        navGrid.ColumnDefinitions[2].Width = _isSidebarCollapsed ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        conversationIcon.Margin = _isSidebarCollapsed
            ? new Thickness(0)
            : new Thickness(12, 0, 12, 0);
        conversationIcon.HorizontalAlignment = HorizontalAlignment.Center;
        helpCard.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        skillExportButton.Visibility = !_isSidebarCollapsed && _skillTransferActionsUnlocked ? Visibility.Visible : Visibility.Collapsed;
        skillImportButton.Visibility = !_isSidebarCollapsed && _skillTransferActionsUnlocked ? Visibility.Visible : Visibility.Collapsed;
        statusCard.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

        newChatButton.Width = _isSidebarCollapsed ? 48 : double.NaN;
        newChatButton.Height = 44;
        newChatButton.HorizontalAlignment = _isSidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        newChatButton.Margin = _isSidebarCollapsed
            ? new Thickness(0, 0, 0, 20)
            : new Thickness(0, 0, 0, 28);
        newChatLabel.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        newChatIcon.FontSize = _isSidebarCollapsed ? 22 : 18;
        newChatIcon.HorizontalAlignment = HorizontalAlignment.Center;
        newChatButton.ToolTip = _isSidebarCollapsed ? "Nueva conversación" : null;
        newChatButton.Padding = _isSidebarCollapsed ? new Thickness(0) : new Thickness(22, 11, 22, 11);

        toggleButton.Width = 34;
        toggleButton.Height = 34;
        toggleButton.Margin = _isSidebarCollapsed
            ? new Thickness(0, 0, 0, 8)
            : new Thickness(0, 0, 0, 8);
        toggleButton.HorizontalAlignment = _isSidebarCollapsed ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        sidebarToggleIcon.Symbol = _isSidebarCollapsed
            ? SymbolRegular.ChevronRight24
            : SymbolRegular.ChevronLeft24;
        toggleButton.ToolTip = _isSidebarCollapsed ? "Expandir barra lateral" : "Contraer barra lateral";
    }

    private void ApplyWindowIcon()
    {
        if (System.Windows.Application.Current.Resources["ChatSimproLogo"] is not ImageSource logo)
            return;

        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
            context.DrawImage(logo, new Rect(0, 0, 256, 256));

        var bitmap = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();

        Icon = bitmap;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.InitializeAsync();
        MessageInput.Focus();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _viewModel.Messages.CollectionChanged -= Messages_CollectionChanged;
    }

    private void Messages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Reset)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => ChatScrollViewer.ScrollToEnd()));
    }

    private void MarkdownViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        // El MarkdownViewer puede consumir la rueda del ratón internamente.
        // Reenviamos el desplazamiento al ScrollViewer principal del chat.
        ChatScrollViewer.ScrollToVerticalOffset(
            ChatScrollViewer.VerticalOffset - e.Delta);

        e.Handled = true;
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.IsBusy))
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => ChatScrollViewer.ScrollToEnd()));
    }

    private async void ExportMessagePdf_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button exportButton ||
            exportButton.DataContext is not ChatSimproAI.Models.Message message ||
            message.IsUser)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Exportar respuesta a PDF",
            Filter = "Documento PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = $"SimproNexusAI_Respuesta_{message.Timestamp:yyyyMMdd_HHmm}.pdf"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            exportButton.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;

            await Task.Run(() => _pdfExporter.ExportMessage(message, dialog.FileName));

            MessageBox.Show(this, $"La respuesta se exportó correctamente.\\n\\n{dialog.FileName}",
                "PDF generado", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"No se pudo exportar la respuesta.\\n\\n{ex.GetBaseException().Message}",
                "Error al exportar PDF", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            exportButton.IsEnabled = true;
        }
    }

    private void MessageInput_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_viewModel.IsAutocompleteOpen)
        {
            if (e.Key is Key.Down or Key.Up)
            {
                e.Handled = true;
                if (AutocompleteList.Items.Count > 0)
                {
                    int index = AutocompleteList.SelectedIndex;
                    index = e.Key == Key.Down
                        ? Math.Min(index + 1, AutocompleteList.Items.Count - 1)
                        : Math.Max(index < 0 ? 0 : index - 1, 0);
                    AutocompleteList.SelectedIndex = index;
                    AutocompleteList.ScrollIntoView(AutocompleteList.SelectedItem);
                }
                return;
            }

            if (e.Key is Key.Enter or Key.Tab)
            {
                e.Handled = true;
                if (AutocompleteList.SelectedItem is ChatSimproAI.Models.AutocompleteSuggestion selected)
                    _viewModel.SelectAutocompleteSuggestion(selected);
                else if (AutocompleteList.Items.Count > 0 && AutocompleteList.Items[0] is ChatSimproAI.Models.AutocompleteSuggestion first)
                    _viewModel.SelectAutocompleteSuggestion(first);

                MessageInput.CaretIndex = MessageInput.Text.Length;
                MessageInput.Focus();
                return;
            }

            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                _viewModel.IsAutocompleteOpen = false;
                return;
            }
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
        {
            e.Handled = true;
            if (_viewModel.SendCommand.CanExecute(null))
                _viewModel.SendCommand.Execute(null);
        }
    }

    private void AutocompleteList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (AutocompleteList.SelectedItem is ChatSimproAI.Models.AutocompleteSuggestion selected)
        {
            _viewModel.SelectAutocompleteSuggestion(selected);
            MessageInput.CaretIndex = MessageInput.Text.Length;
            MessageInput.Focus();
        }
    }

    private void RegenerateMessage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button ||
            button.DataContext is not ChatSimproAI.Models.Message message ||
            !message.IsLatestAssistant ||
            !_viewModel.RegenerateCommand.CanExecute(null))
        {
            return;
        }

        _viewModel.RegenerateCommand.Execute(null);
    }

    private void CopyMessage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button ||
            button.DataContext is not ChatSimproAI.Models.Message message ||
            string.IsNullOrEmpty(message.Content))
        {
            return;
        }

        Clipboard.SetText(message.Content);

        // En XAML el contenido del botón es directamente un SymbolIcon.
        // No se debe buscar un StackPanel ni una etiqueta de texto.
        if (button.Content is not SymbolIcon icon)
            return;

        if (button.Tag is DispatcherTimer previousTimer)
            previousTimer.Stop();

        icon.Symbol = SymbolRegular.Checkmark24;
        icon.Foreground = System.Windows.Media.Brushes.ForestGreen;
        button.Background = System.Windows.Media.Brushes.Honeydew;
        button.ToolTip = "Mensaje copiado";

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!ReferenceEquals(button.Tag, timer))
                return;

            icon.Symbol = SymbolRegular.SaveCopy24;
            icon.Foreground = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#64748B"));
            button.Background = System.Windows.Media.Brushes.Transparent;
            button.ToolTip = "Copiar respuesta";
            button.Tag = null;
        };

        button.Tag = timer;
        timer.Start();
    }

    private void ExportSkills_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Exportar Skills",
            Filter = "Paquete Simpro Skills (*.simproskills)|*.simproskills",
            DefaultExt = ".simproskills",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = "SimproSkills_Transferencia.simproskills"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        string? password = PromptTransferPassword("Crear contraseña del paquete");
        if (password == null)
            return;
        string? confirmation = PromptTransferPassword("Confirmar contraseña del paquete");
        if (confirmation == null)
            return;
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            MessageBox.Show(this, "Las contraseñas no coinciden.", "Exportar Skills",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _viewModel.ExportSkills(dialog.FileName, password);
            MessageBox.Show(this, "Los Skills se exportaron correctamente. Conserva el paquete y su contraseña.",
                "Exportación completada", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.GetBaseException().Message, "No se pudieron exportar los Skills",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportSkills_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Importar Skills",
            Filter = "Paquete Simpro Skills (*.simproskills)|*.simproskills",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;

        string? password = PromptTransferPassword("Introduce la contraseña del paquete");
        if (password == null)
            return;
        try
        {
            int imported = _viewModel.ImportSkills(dialog.FileName, password);
            MessageBox.Show(this, $"Se importaron {imported} Skill(s). Ya están cifrados con la clave local de este equipo.",
                "Importación completada", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.GetBaseException().Message, "No se pudieron importar los Skills",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? PromptTransferPassword(string title)
    {
        var dialog = new Window
        {
            Title = title,
            Owner = this,
            Width = 460,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false
        };

        var card = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(225, 232, 240)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(26),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 4,
                Opacity = 0.16,
                Color = Colors.Black
            }
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var icon = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromRgb(234, 244, 255)),
            Child = new SymbolIcon
            {
                Symbol = SymbolRegular.LockClosed24,
                FontSize = 22,
                Foreground = new SolidColorBrush(Color.FromRgb(22, 119, 210)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        header.Children.Add(icon);
        var heading = new StackPanel { Margin = new Thickness(13, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        heading.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(23, 43, 58))
        });
        heading.Children.Add(new TextBlock
        {
            Text = title.StartsWith("Crear", StringComparison.OrdinalIgnoreCase)
                ? "Protege el paquete para trasladar tus Skills."
                : "Introduce la contraseña para desbloquear el paquete.",
            Margin = new Thickness(0, 3, 0, 0),
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromRgb(113, 131, 151))
        });
        header.Children.Add(heading);
        Grid.SetRow(header, 0);
        layout.Children.Add(header);

        var fieldLabel = new TextBlock
        {
            Text = "CONTRASEÑA",
            Margin = new Thickness(0, 18, 0, 8),
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139))
        };
        Grid.SetRow(fieldLabel, 1);
        layout.Children.Add(fieldLabel);

        var passwordContainer = new Grid { Height = 44 };
        var passwordBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(215, 225, 236)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9)
        };
        passwordContainer.Children.Add(passwordBorder);

        var passwordBox = new PasswordBox
        {
            Margin = new Thickness(12, 0, 76, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0)
        };
        var visiblePassword = new System.Windows.Controls.TextBox
        {
            Margin = new Thickness(12, 0, 76, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 13,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0),
            Visibility = Visibility.Collapsed
        };
        var revealButton = new Button
        {
            Content = "Mostrar",
            Width = 62,
            Height = 30,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 7, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.FromRgb(22, 119, 210)),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Cursor = Cursors.Hand
        };
        passwordContainer.Children.Add(passwordBox);
        passwordContainer.Children.Add(visiblePassword);
        passwordContainer.Children.Add(revealButton);
        Grid.SetRow(passwordContainer, 2);
        layout.Children.Add(passwordContainer);

        var footer = new Grid { Margin = new Thickness(0, 18, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var hint = new TextBlock
        {
            Text = "Mínimo 8 caracteres",
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(132, 147, 165))
        };
        Grid.SetColumn(hint, 0);
        footer.Children.Add(hint);

        var cancelButton = new Button
        {
            Content = "Cancelar",
            Width = 88,
            Height = 36,
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true,
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(215, 225, 236)),
            BorderThickness = new Thickness(1),
            Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            FontSize = 11,
            Cursor = Cursors.Hand
        };
        Grid.SetColumn(cancelButton, 1);
        footer.Children.Add(cancelButton);

        var confirmButton = new Button
        {
            Content = "Continuar",
            Width = 100,
            Height = 36,
            IsDefault = true,
            IsEnabled = false,
            Background = new SolidColorBrush(Color.FromRgb(22, 119, 210)),
            BorderThickness = new Thickness(0),
            Foreground = Brushes.White,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Cursor = Cursors.Hand
        };
        Grid.SetColumn(confirmButton, 2);
        footer.Children.Add(confirmButton);
        Grid.SetRow(footer, 4);
        layout.Children.Add(footer);

        void UpdatePasswordState()
        {
            string value = visiblePassword.Visibility == Visibility.Visible
                ? visiblePassword.Text
                : passwordBox.Password;
            confirmButton.IsEnabled = value.Length >= 8;
            hint.Text = value.Length >= 8
                ? "Contraseña válida"
                : $"{value.Length}/8 caracteres como mínimo";
            hint.Foreground = value.Length >= 8
                ? new SolidColorBrush(Color.FromRgb(22, 163, 74))
                : new SolidColorBrush(Color.FromRgb(132, 147, 165));
        }

        passwordBox.PasswordChanged += (_, _) =>
        {
            if (visiblePassword.Visibility != Visibility.Visible)
                visiblePassword.Text = passwordBox.Password;
            UpdatePasswordState();
        };
        visiblePassword.TextChanged += (_, _) =>
        {
            if (visiblePassword.Visibility == Visibility.Visible)
                passwordBox.Password = visiblePassword.Text;
            UpdatePasswordState();
        };
        revealButton.Click += (_, _) =>
        {
            bool show = visiblePassword.Visibility != Visibility.Visible;
            if (show)
            {
                visiblePassword.Text = passwordBox.Password;
                passwordBox.Visibility = Visibility.Collapsed;
                visiblePassword.Visibility = Visibility.Visible;
                revealButton.Content = "Ocultar";
                visiblePassword.Focus();
                visiblePassword.CaretIndex = visiblePassword.Text.Length;
            }
            else
            {
                passwordBox.Password = visiblePassword.Text;
                visiblePassword.Visibility = Visibility.Collapsed;
                passwordBox.Visibility = Visibility.Visible;
                revealButton.Content = "Mostrar";
                passwordBox.Focus();
            }
        };
        confirmButton.Click += (_, _) =>
        {
            string value = passwordBox.Password;
            if (value.Length < 8)
                return;
            dialog.DialogResult = true;
        };

        card.Child = layout;
        dialog.Content = card;
        dialog.Loaded += (_, _) => passwordBox.Focus();
        return dialog.ShowDialog() == true ? passwordBox.Password : null;
    }


    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Atajo reservado para mostrar u ocultar las funciones administrativas.
        if (e.Key == Key.S &&
            Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt))
        {
            _skillTransferActionsUnlocked = !_skillTransferActionsUnlocked;

            var exportButton = (Button)FindName("SkillExportButton");
            var importButton = (Button)FindName("SkillImportButton");
            Visibility visibility = _skillTransferActionsUnlocked && !_isSidebarCollapsed
                ? Visibility.Visible
                : Visibility.Collapsed;

            exportButton.Visibility = visibility;
            importButton.Visibility = visibility;
            e.Handled = true;
        }
    }


}
