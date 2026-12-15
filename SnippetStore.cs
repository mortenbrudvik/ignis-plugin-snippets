using System.Text;

namespace Ignis.Plugin.Snippets;

/// <summary>What the file holds now: the snippets, or the reason it could not be read (then there are none).</summary>
public sealed record SnippetLoad(IReadOnlyList<Snippet> Snippets, string? Error);

/// <summary>
/// snippets.txt in the plugin's data folder. It is made once, when it does not exist, and never written again. It is
/// read again only when its last-write time or size changed, so asking for it on every query is cheap.
/// </summary>
public sealed class SnippetStore(string directory)
{
    internal const long MaxFileBytes = 1_048_576;

    private readonly object _lock = new();
    private (DateTime Written, long Length)? _stamp;
    private SnippetLoad? _last;

    internal Action<string>? BeforeFirstRunMove { get; init; }

    public string FilePath => Path.Combine(directory, "snippets.txt");

    internal static readonly string FirstRunText = string.Join("\r\n",
        "# Snippets for Ignis. Type 'sn' in Ignis to find one; Enter pastes it.",
        "# A line that starts with \"## \" begins a snippet and holds its name.",
        "# Everything under it, up to the next \"## \" line, is the text that is pasted.",
        "# Lines before the first \"## \" line, like these, are notes and are never pasted.",
        "",
        "## sig",
        "Best regards,",
        "Your Name",
        "",
        "## addr",
        "Your Name",
        "Street 1",
        "0000 City",
        "");

    public SnippetLoad Get()
    {
        lock (_lock)
        {
            try
            {
                if (!File.Exists(FilePath))
                    CreateFirstRunFile();

                var info = new FileInfo(FilePath);
                var stamp = (info.LastWriteTimeUtc, info.Length);
                if (_last is not null && _stamp == stamp)
                    return _last;

                SnippetLoad load;
                if (info.Length > MaxFileBytes)
                    load = new SnippetLoad([], "The file is larger than 1 MB.");
                else
                    load = new SnippetLoad(SnippetParser.Parse(ReadAll()), null);

                _stamp = stamp;
                return _last = load;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException
                                          or System.Security.SecurityException)
            {
                // Not remembered: the next query tries again, so a file another program let go of is read then.
                _stamp = null;
                _last = null;
                return new SnippetLoad([], "The file can't be read now. Another program may have it open.");
            }
        }
    }

    private string ReadAll()
    {
        using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Written whole beside the file, then moved into place: a plugin stopped half way leaves no half snippets.txt.
    /// The move never overwrites, so a file that appeared meanwhile is kept.
    /// </summary>
    private void CreateFirstRunFile()
    {
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, "snippets.txt." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temp, new UTF8Encoding(false).GetBytes(FirstRunText));
            BeforeFirstRunMove?.Invoke(temp);
            File.Move(temp, FilePath, overwrite: false);
        }
        catch (IOException) when (File.Exists(FilePath))
        {
        }
        finally
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
