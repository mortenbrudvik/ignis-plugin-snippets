namespace Ignis.Plugin.Snippets;

public sealed record SnippetLoad(IReadOnlyList<Snippet> Snippets, string? Error);

public sealed class SnippetStore(string directory)
{
    internal const long MaxFileBytes = 1_048_576;
    public string FilePath => Path.Combine(directory, "snippets.txt");
    public SnippetLoad Get() => throw new NotImplementedException();
}
