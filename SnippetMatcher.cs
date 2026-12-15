namespace Ignis.Plugin.Snippets;

/// <summary>Finds snippets for the text after "sn": by name first (exact, word start, contains), then by text.</summary>
public static class SnippetMatcher
{
    /// <summary>The indexes of the matching snippets, best match first; equal matches stay in file order.</summary>
    public static List<int> Match(IReadOnlyList<Snippet> snippets, string query)
    {
        query = query.Trim();
        if (query.Length == 0)
            return Enumerable.Range(0, snippets.Count).ToList();

        return Enumerable.Range(0, snippets.Count)
            .Select(i => (Index: i, Rank: Rank(snippets[i], query)))
            .Where(m => m.Rank >= 0)
            .OrderBy(m => m.Rank) // a stable sort: file order breaks ties
            .Select(m => m.Index)
            .ToList();
    }

    private static int Rank(Snippet snippet, string query)
    {
        if (snippet.Name.Equals(query, StringComparison.OrdinalIgnoreCase))
            return 0;
        if (StartsAWord(snippet.Name, query))
            return 1;
        if (snippet.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 2;
        return snippet.Text.Contains(query, StringComparison.OrdinalIgnoreCase) ? 3 : -1;
    }

    private static bool StartsAWord(string name, string query)
    {
        for (var at = name.IndexOf(query, StringComparison.OrdinalIgnoreCase);
             at >= 0;
             at = at + 1 < name.Length ? name.IndexOf(query, at + 1, StringComparison.OrdinalIgnoreCase) : -1)
        {
            if (at == 0 || !char.IsLetterOrDigit(name[at - 1]))
                return true;
        }

        return false;
    }
}
