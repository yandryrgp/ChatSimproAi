namespace ChatSimproAI.Application.Documents;

public interface IDocumentPicker
{
    IReadOnlyList<string> PickDocuments();

    string? PickFolder();
}
