using ChatSimproAI.Application.Documents;
using Microsoft.Win32;

namespace ChatSimproAI.Presentation.Dialogs;

public sealed class WpfDocumentPicker : IDocumentPicker
{
    public IReadOnlyList<string> PickDocuments()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar documentos",
            Filter = "Documentos compatibles (*.pdf;*.docx;*.txt)|*.pdf;*.docx;*.txt",
            Multiselect = true
        };

        return dialog.ShowDialog() == true
            ? dialog.FileNames
            : Array.Empty<string>();
    }

    public string? PickFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Seleccionar carpeta de documentos",
            Multiselect = false
        };

        return dialog.ShowDialog() == true
            ? dialog.FolderName
            : null;
    }
}
