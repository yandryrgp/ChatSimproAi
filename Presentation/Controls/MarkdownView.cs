using Markdig;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChatSimproAI.Presentation.Controls;

/// <summary>
/// Renderiza Markdown como HTML adaptable dentro de WPF mediante WebView2.
/// </summary>
public sealed class MarkdownView : Grid
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml()
        .Build();

    private readonly WebView2 _browser = new();
    private readonly TextBlock _fallback = new()
    {
        TextWrapping = TextWrapping.Wrap,
        FontSize = 13,
        Foreground = Brushes.DimGray,
        Visibility = Visibility.Collapsed
    };

    private bool _initialized;
    private bool _initializing;
    private bool _navigationCompleted;

    public static readonly DependencyProperty MarkdownProperty =
        DependencyProperty.Register(
            nameof(Markdown),
            typeof(string),
            typeof(MarkdownView),
            new PropertyMetadata(string.Empty, OnContentChanged));

    public static readonly DependencyProperty IsUserProperty =
        DependencyProperty.Register(
            nameof(IsUser),
            typeof(bool),
            typeof(MarkdownView),
            new PropertyMetadata(false, OnContentChanged));

    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    public bool IsUser
    {
        get => (bool)GetValue(IsUserProperty);
        set => SetValue(IsUserProperty, value);
    }

    public MarkdownView()
    {
        MinHeight = 36;
        Height = double.NaN;
        ClipToBounds = true;

        _browser.Visibility = Visibility.Collapsed;
        _fallback.Visibility = Visibility.Visible;

        Children.Add(_browser);
        Children.Add(_fallback);

        _fallback.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(Markdown))
        {
            Source = this,
            Mode = System.Windows.Data.BindingMode.OneWay
        });

        Loaded += MarkdownView_Loaded;
        Unloaded += MarkdownView_Unloaded;
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is MarkdownView view)
            view.RenderMarkdown();
    }

    private async void MarkdownView_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialized || _initializing)
            return;

        _initializing = true;

        try
        {
            await _browser.EnsureCoreWebView2Async();

            _browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            _browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            _browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            _browser.CoreWebView2.Settings.IsZoomControlEnabled = false;
            _browser.CoreWebView2.Settings.IsWebMessageEnabled = true;

            _browser.CoreWebView2.NavigationStarting += CoreWebView2_NavigationStarting;
            _browser.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
            _browser.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;

            _initialized = true;
            RenderMarkdown();
        }
        catch (Exception ex)
        {
            _browser.Visibility = Visibility.Collapsed;
            _fallback.Text = (Markdown ?? string.Empty) +
                             "\n\n[Vista Markdown simplificada: no se pudo iniciar WebView2. " +
                             "Comprueba que Microsoft Edge WebView2 Runtime esté instalado.]";
            _fallback.Visibility = Visibility.Visible;
            Height = double.NaN;
        }
        finally
        {
            _initializing = false;
        }
    }

    private void MarkdownView_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            _browser.CoreWebView2.NavigationStarting -= CoreWebView2_NavigationStarting;
            _browser.CoreWebView2.NavigationCompleted -= CoreWebView2_NavigationCompleted;
            _browser.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
        }
    }

    private void CoreWebView2_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // No bloquear la navegación interna que WebView2 necesita para cargar NavigateToString.
        if (!e.IsUserInitiated ||
            !Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri))
            return;

        if (uri.Scheme is "http" or "https" or "mailto")
        {
            e.Cancel = true;

            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch
            {
                // No interrumpir el chat si Windows no puede abrir el vínculo.
            }
        }
        else
        {
            e.Cancel = true;
        }
    }

    private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            _browser.Visibility = Visibility.Collapsed;
            _fallback.Text = (Markdown ?? string.Empty) +
                Environment.NewLine + Environment.NewLine +
                $"[WebView2 no pudo cargar el documento HTML. Estado: {e.WebErrorStatus}. Se muestra el texto original.]";
            _fallback.Visibility = Visibility.Visible;
            Height = double.NaN;
            return;
        }

        _navigationCompleted = true;
        _fallback.Visibility = Visibility.Collapsed;
        _browser.Visibility = Visibility.Visible;

        try
        {
            string result = await _browser.ExecuteScriptAsync(
                "Math.max(document.body.scrollHeight, document.documentElement.scrollHeight).toString()");
            if (int.TryParse(result.Trim('"'), NumberStyles.Integer, CultureInfo.InvariantCulture, out int measured))
                Height = Math.Clamp(measured + 12, 36, 12000);
        }
        catch
        {
            // El contenido permanece visible; el script de ResizeObserver seguirá intentando ajustar la altura.
        }
    }

    private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_navigationCompleted &&
            int.TryParse(e.TryGetWebMessageAsString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int contentHeight))
        {
            Height = Math.Clamp(contentHeight + 12, 36, 12000);
        }
    }

    private void RenderMarkdown()
    {
        if (!_initialized)
        {
            _fallback.Text = Markdown ?? string.Empty;
            return;
        }

        string markdown = Markdown ?? string.Empty;
        string html = Markdig.Markdown.ToHtml(markdown, Pipeline);
        string foreground = IsUser ? "#18324F" : "#1B2A3A";
        string link = IsUser ? "#155FA0" : "#1769AA";

        string document = $$"""
            <!DOCTYPE html>
            <html lang="es">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <style>
                * { box-sizing: border-box; }
                html, body { margin: 0; padding: 0; width: 100%; overflow-wrap: anywhere; }
                body {
                  color: {{foreground}};
                  background: transparent;
                  font-family: "Segoe UI", Arial, sans-serif;
                  font-size: 14px;
                  line-height: 1.58;
                  word-break: normal;
                }
                body > :first-child { margin-top: 0; }
                body > :last-child { margin-bottom: 0; }
                p { margin: 0 0 12px; }
                h1, h2, h3, h4, h5, h6 {
                  color: #173B5E; line-height: 1.3; margin: 20px 0 9px;
                  font-weight: 650;
                }
                h1 { font-size: 1.55em; } h2 { font-size: 1.35em; }
                h3 { font-size: 1.16em; } h4, h5, h6 { font-size: 1.05em; }
                strong { font-weight: 700; }
                a { color: {{link}}; text-decoration: none; }
                a:hover { text-decoration: underline; }
                ul, ol { padding-left: 25px; margin: 7px 0 14px; }
                li { margin: 3px 0; }
                blockquote {
                  margin: 12px 0; padding: 8px 14px;
                  border-left: 4px solid #7BA8D0; background: #F1F6FB;
                  color: #40566B; border-radius: 0 7px 7px 0;
                }
                hr { border: 0; border-top: 1px solid #DCE5EE; margin: 18px 0; }
                table {
                  width: 100%; border-collapse: separate; border-spacing: 0;
                  margin: 12px 0 16px; font-size: 13px;
                  border: 1px solid #D5E0EA; border-radius: 8px;
                  overflow: hidden; table-layout: auto;
                }
                thead th {
                  background: #174F7A; color: #FFFFFF; font-weight: 650;
                  text-align: left; padding: 10px 12px; border-right: 1px solid #426C8E;
                }
                tbody td {
                  padding: 9px 12px; border-top: 1px solid #DCE5EE;
                  border-right: 1px solid #E2E9F0; vertical-align: top;
                }
                tbody tr:nth-child(even) { background: #F1F5F9; }
                th:last-child, td:last-child { border-right: 0; }
                pre {
                  max-width: 100%; overflow-x: auto; margin: 12px 0;
                  padding: 14px 16px; border-radius: 9px;
                  background: #111827; color: #E5E7EB;
                  font: 12px/1.55 Consolas, "Cascadia Code", monospace;
                  white-space: pre; tab-size: 4;
                }
                code {
                  font-family: Consolas, "Cascadia Code", monospace;
                  font-size: .92em;
                }
                :not(pre) > code {
                  color: #A12D52; background: #F1F3F6;
                  padding: 2px 5px; border-radius: 4px;
                }
                img { max-width: 100%; height: auto; border-radius: 7px; }
                input[type=checkbox] { margin-right: 6px; }
              </style>
            </head>
            <body>
              {{html}}
              <script>
                const sendHeight = () => {
                  const height = Math.ceil(document.documentElement.scrollHeight);
                  window.chrome.webview.postMessage(String(height));
                };
                new ResizeObserver(sendHeight).observe(document.body);
                window.addEventListener('load', sendHeight);
                setTimeout(sendHeight, 80);
                setTimeout(sendHeight, 300);
              </script>
            </body>
            </html>
            """;

        _navigationCompleted = false;
        _browser.Visibility = Visibility.Collapsed;
        _fallback.Text = markdown;
        _fallback.Visibility = Visibility.Visible;
        Height = double.NaN;
        _browser.NavigateToString(document);
    }
}
