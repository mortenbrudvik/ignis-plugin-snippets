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

    /// <summary>
    /// The whole query as one string ranks 0, 2, 4 or 6 (name exact, word start, contains, text). Otherwise every word
    /// of it must match on its own, in the name or the text, in any order: the rank is then the worst of the words
    /// on the same scale, plus 1, so a phrase match always comes first.
    /// </summary>
    private static int Rank(Snippet snippet, string query)
    {
        var phrase = WordRank(snippet, query);
        if (phrase >= 0)
            return phrase * 2;

        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 2)
            return -1;
        var worst = 0;
        foreach (var word in words)
        {
            var rank = WordRank(snippet, word);
            if (rank < 0)
                return -1;
            worst = Math.Max(worst, rank);
        }

        return worst * 2 + 1;
    }

    private static int WordRank(Snippet snippet, string query)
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
