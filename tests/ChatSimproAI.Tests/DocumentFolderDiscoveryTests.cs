using ChatSimproAI.Services;

namespace ChatSimproAI.Tests;

public class DocumentFolderDiscoveryTests
{
    [Fact]
    public void DiscoversSupportedFilesRecursivelyAndIgnoresOtherExtensions()
    {
        string root = Path.Combine(Path.GetTempPath(), "ChatSimproAI-" + Guid.NewGuid());
        string nested = Path.Combine(root, "subfolder");
        Directory.CreateDirectory(nested);

        try
        {
            File.WriteAllText(Path.Combine(root, "guide.pdf"), "placeholder");
            File.WriteAllText(Path.Combine(nested, "manual.docx"), "placeholder");
            File.WriteAllText(Path.Combine(nested, "notes.txt"), "placeholder");
            File.WriteAllText(Path.Combine(root, "readme.md"), "ignored");

            var files = new DocumentService().GetSupportedFiles(root);

            Assert.Equal(3, files.Count);
            Assert.Contains(files, path => path.EndsWith("guide.pdf", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(files, path => path.EndsWith("manual.docx", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(files, path => path.EndsWith("notes.txt", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(files, path => path.EndsWith("readme.md", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
