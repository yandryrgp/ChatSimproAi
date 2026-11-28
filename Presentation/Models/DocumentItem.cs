using ChatSimproAI.Core.Documents;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ChatSimproAI.Models
{
    public partial class DocumentItem : ObservableObject
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [ObservableProperty]
        private string fileName = string.Empty;

        [ObservableProperty]
        private string filePath = string.Empty;

        [ObservableProperty]
        private string extension = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CharacterCount))]
        private string content = string.Empty;

        [ObservableProperty]
        private string status = "Pendiente";

        public bool IsFolderDocument { get; set; }

        public List<DocumentChunk> Chunks { get; set; } = new();

        public int ChunkCount => Chunks.Count;

        public int CharacterCount => Content.Length;

        public string FileIcon => Extension.ToLowerInvariant() switch
        {
            ".pdf" => "PDF",
            ".docx" => "W",
            ".txt" => "TXT",
            _ => "FILE"
        };

        public string FileIconColor => Extension.ToLowerInvariant() switch
        {
            ".pdf" => "#E34B4B",
            ".docx" => "#2878C8",
            ".txt" => "#718096",
            _ => "#64748B"
        };
    }
}
