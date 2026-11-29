namespace ChatSimproAI.Core.Documents;

public sealed record DocumentChunk(
    string DocumentId,
    string FileName,
    int Index,
    string Content,
    int StartCharacter,
    int EndCharacter,
    int? PageNumber = null,
    string SectionPath = "");