
namespace ChatSimproAI.Models
{
    public enum MessagePartType
    {
        Markdown,
        Table
    }

    public class MessagePart
    {
        public MessagePartType Type { get; set; }

        // Contenido Markdown cuando el bloque no es una tabla.
        public string Content { get; set; } = string.Empty;

        // Encabezados de la tabla.
        public List<string> Headers { get; set; } = new();

        // Filas de datos de la tabla.
        public List<List<string>> Rows { get; set; } = new();

        public bool IsMarkdown => Type == MessagePartType.Markdown;

        public bool IsTable => Type == MessagePartType.Table;
    }
}
