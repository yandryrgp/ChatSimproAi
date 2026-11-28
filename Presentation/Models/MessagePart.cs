
namespace ChatSimproAI.Models
{
    public enum MessagePartType
    {
        Markdown,
        Table,
        Code
    }

    public class MessagePart
    {
        public MessagePartType Type { get; set; }

        // Contenido Markdown cuando el bloque no es una tabla.
        public string Content { get; set; } = string.Empty;

        // Lenguaje identificado para bloques de código.
        public string Language { get; set; } = "text";

        // Encabezados de la tabla.
        public List<string> Headers { get; set; } = new();

        // Filas de datos de la tabla.
        public List<List<string>> Rows { get; set; } = new();

        public bool IsMarkdown => Type == MessagePartType.Markdown;

        public bool IsTable => Type == MessagePartType.Table;

        public bool IsCode => Type == MessagePartType.Code;
    }
}
