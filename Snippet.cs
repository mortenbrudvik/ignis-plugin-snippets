namespace Ignis.Plugin.Snippets;

/// <summary>One snippet of snippets.txt: the name after "## " and the text under it, lines joined with CRLF.</summary>
public sealed record Snippet(string Name, string Text);

/// <summary>
/// Reads the snippets file. A line starting with "## " begins a snippet and holds its name; the lines after it, up to
/// the next such line, are its text. Lines before the first header are comments. "##" with no space is text.
/// </summary>
public static class SnippetParser
{
    internal const string UnnamedName = "Unnamed";

    public static List<Snippet> Parse(string content)
    {
        var lines = content.Split('\n').Select(l => l.EndsWith('\r') ? l[..^1] : l).ToList();
        // A file that ends with a newline splits into one empty piece more; it is not a line of the last snippet.
        if (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        var snippets = new List<Snippet>();
        string? name = null;
        var body = new List<string>();

        foreach (var line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (name is not null)
                    snippets.Add(new Snippet(name, Join(body)));
                body.Clear();
                var title = line[3..].Trim();
                name = title.Length == 0 ? UnnamedName : title;
            }
            else if (name is not null)
            {
                body.Add(line);
            }
        }

        if (name is not null)
            snippets.Add(new Snippet(name, Join(body)));
        return snippets;
    }

    /// <summary>The lines as the text pasted: one blank line is dropped at each end, the rest is kept as it is.</summary>
    private static string Join(List<string> lines)
    {
        var start = lines.Count > 0 && string.IsNullOrWhiteSpace(lines[0]) ? 1 : 0;
        var end = lines.Count > start && string.IsNullOrWhiteSpace(lines[^1]) ? lines.Count - 1 : lines.Count;
        return string.Join("\r\n", lines.Skip(start).Take(end - start));
    }
}
