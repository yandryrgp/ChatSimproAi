using ChatSimproAI.ViewModels;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ChatSimproAI.Presentation.Views;

public partial class MainWindow : Window
{
    private readonly ChatViewModel _viewModel;

    public MainWindow(ChatViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;

        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.Messages.CollectionChanged += Messages_CollectionChanged;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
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

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChatViewModel.IsBusy))
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => ChatScrollViewer.ScrollToEnd()));
    }

    private void MessageInput_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        MessageInputHighlight.Inlines.Clear();

        string text = MessageInput.Text;
        var matches = System.Text.RegularExpressions.Regex.Matches(
            text,
            @"/(?:skill|docs|db)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        int position = 0;
        foreach (System.Text.RegularExpressions.Match match in matches)
        {
            if (match.Index > position)
                MessageInputHighlight.Inlines.Add(new System.Windows.Documents.Run(text[position..match.Index])
                {
                    Foreground = System.Windows.Media.Brushes.Black
                });

            string color = match.Value.Equals("/skill", StringComparison.OrdinalIgnoreCase)
                ? "#7C3AED"
                : match.Value.Equals("/docs", StringComparison.OrdinalIgnoreCase)
                    ? "#0F8B8D"
                    : "#1677D2";

            MessageInputHighlight.Inlines.Add(new System.Windows.Documents.Run(match.Value)
            {
                Foreground = new System.Windows.Media.SolidColorBrush(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(color))
            });

            position = match.Index + match.Length;
        }

        if (position < text.Length)
            MessageInputHighlight.Inlines.Add(new System.Windows.Documents.Run(text[position..])
            {
                Foreground = System.Windows.Media.Brushes.Black
            });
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

    private void CopyMessage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button button &&
            button.DataContext is ChatSimproAI.Models.Message message &&
            !string.IsNullOrEmpty(message.Content))
        {
            Clipboard.SetText(message.Content);
        }
    }
}
