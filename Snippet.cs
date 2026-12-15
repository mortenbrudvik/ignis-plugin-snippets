namespace Ignis.Plugin.Snippets;

/// <summary>One snippet of snippets.txt: the name after "## " and the text under it, lines joined with CRLF.</summary>
public sealed record Snippet(string Name, string Text);

public static class SnippetParser
{
    public static List<Snippet> Parse(string content) => throw new NotImplementedException();
}
