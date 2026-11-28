using ChatSimproAI.Models;

namespace ChatSimproAI.Tests;

public class MessageTableParsingTests
{
    [Fact]
    public void ParsesMarkdownTableWithOuterPipes()
    {
        var message = new Message { Role = "assistant", Content = """
            | Rol | Descripción |
            | --- | --- |
            | ADMINISTRADOR | Administra el sistema |
            | INSTRUCTOR | Imparte clases |
            """ };

        var table = Assert.Single(message.RenderedParts.Where(p => p.IsTable));
        Assert.Equal(new[] { "Rol", "Descripción" }, table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(new[] { "ADMINISTRADOR", "Administra el sistema" }, table.Rows[0]);
    }

    [Fact]
    public void DoesNotCreateEmptyBoundaryColumnsFromDuplicatedPipes()
    {
        var message = new Message { Role = "assistant", Content = """
            || Rol || Descripción ||
            || --- || --- ||
            || ADMIN || Administra ||
            """ };

        var table = Assert.Single(message.RenderedParts.Where(p => p.IsTable));
        Assert.Equal(2, table.Headers.Count);
        Assert.Equal(2, table.Rows[0].Count);
        Assert.All(table.Headers, header => Assert.False(string.IsNullOrWhiteSpace(header)));
    }

    [Fact]
    public void PreservesEscapedPipeInsideCell()
    {
        var message = new Message { Role = "assistant", Content = """
            | Campo | Valor |
            | --- | --- |
            | Expresión | A \| B |
            """ };

        var table = Assert.Single(message.RenderedParts.Where(p => p.IsTable));
        Assert.Equal("A | B", table.Rows[0][1]);
    }

    [Fact]
    public void PadsShortRowsAndTruncatesUnexpectedExtraCells()
    {
        var message = new Message { Role = "assistant", Content = """
            | A | B | C |
            | --- | --- | --- |
            | 1 | 2 |
            | 3 | 4 | 5 | 6 |
            """ };

        var table = Assert.Single(message.RenderedParts.Where(p => p.IsTable));
        Assert.Equal(3, table.Rows[0].Count);
        Assert.Equal(string.Empty, table.Rows[0][2]);
        Assert.Equal(3, table.Rows[1].Count);
        Assert.Equal(new[] { "3", "4", "5" }, table.Rows[1]);
    }

    [Fact]
    public void DoesNotParseTableSyntaxInsideFencedCodeBlock()
    {
        var message = new Message { Role = "assistant", Content = """
            ~~~text
            | A | B |
            | --- | --- |
            ~~~
            """ };

        Assert.DoesNotContain(message.RenderedParts, part => part.IsTable);
        Assert.Contains(message.RenderedParts, part => part.IsCode);
    }
}
