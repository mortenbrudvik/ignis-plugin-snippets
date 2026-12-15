namespace Ignis.Plugin.Snippets;

/// <summary>One snippet of snippets.txt: the name after "## " and the text under it, lines joined with CRLF.</summary>
public sealed record Snippet(string Name, string Text);

/// <summary>
/// Reads the snippets file. A line starting with "## " begins a snippet and holds its name; the lines after it, up to
/// the next such line, are its text. Lines before the first header are comments. "##" with no space is text, and so is a "##" line with no name after it (a snippet needs a name); a tab may stand for the space.
/// </summary>
public static class SnippetParser
{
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
            if (IsHeader(line, out var title))
            {
                if (name is not null)
                    snippets.Add(new Snippet(name, Join(body)));
                body.Clear();
                name = title;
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

    private static bool IsHeader(string line, out string name)
    {
        name = "";
        if (line.Length < 3 || line[0] != '#' || line[1] != '#' || (line[2] != ' ' && line[2] != '\t'))
            return false;
        name = line[3..].Trim();
        return name.Length > 0;
    }

    /// <summary>The lines as the text pasted: one blank line is dropped at each end, the rest is kept as it is.</summary>
    private static string Join(List<string> lines)
    {
        var start = lines.Count > 0 && string.IsNullOrWhiteSpace(lines[0]) ? 1 : 0;
        var end = lines.Count > start && string.IsNullOrWhiteSpace(lines[^1]) ? lines.Count - 1 : lines.Count;
        return string.Join("\r\n", lines.Skip(start).Take(end - start));
    }
}
