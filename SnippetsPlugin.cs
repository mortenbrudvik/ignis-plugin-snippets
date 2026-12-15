using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;

namespace Ignis.Plugin.Snippets;

/// <summary>
/// Snippets: <c>sn</c> lists and searches the snippets of snippets.txt, Enter pastes one. The file is the user's: it
/// is made once and never written again. No log line holds snippet text.
/// </summary>
public sealed class SnippetsPlugin : IQueryHandler, IActionHandler, IPluginStartup
{
    internal const int MaxRows = 50;
    internal const int MaxSubtitleLength = 100;
    internal const int MaxPreviewLength = 20_000;

    /// <summary>
    /// The most a snippet may take as the JSON of one host message (paste or copy). Ignis allows 4 MB a message; this
    /// leaves room for the rest of it.
    /// </summary>
    internal const int MaxMessageBytes = 3_500_000;

    /// <summary>
    /// A text up to this many bytes (as the JSON of a result writes it) is copied by Ignis itself, from the result.
    /// A larger one would make the result too large (Ignis allows 1 MB), so the plugin copies it when asked.
    /// </summary>
    internal const int MaxBuiltInCopyBytes = 100_000;

    private SnippetStore? _store;
    private IHostCalls? _host;
    private IPluginLogger? _logger;
    private Task? _load;

    /// <summary>For the program: the store and the host calls are made once Ignis has given the plugin its context.</summary>
    public SnippetsPlugin()
    {
    }

    /// <summary>For the tests.</summary>
    internal SnippetsPlugin(SnippetStore store, IHostCalls host, IPluginLogger? logger)
    {
        _store = store;
        _host = host;
        _logger = logger;
    }

    /// <summary>Loads at once, for the tests.</summary>
    internal void Start() => StartLoadingAsync().GetAwaiter().GetResult();

    public Task StartAsync(PluginContext context, CancellationToken ct)
    {
        _logger = context.Logger;
        _host = new SdkHostCalls(context.Host);
        _store = new SnippetStore(context.DataDirectory);
        // In the background: Ignis waits for StartAsync, and a query that comes before the load ends waits for it.
        _ = StartLoadingAsync();
        return Task.CompletedTask;
    }

    internal Task StartLoadingAsync() => _load ??= Task.Run(() => _store!.Get());

    public async IAsyncEnumerable<PluginResult> QueryAsync(
        PluginQuery query, [EnumeratorCancellation] CancellationToken ct)
    {
        await StartLoadingAsync().ConfigureAwait(false);
        var load = _store!.Get();

        if (load.Error is { } error)
        {
            yield return new PluginResult("error", "Snippets can't be read") { Subtitle = error };
        }
        else if (load.Snippets.Count == 0)
        {
            yield return new PluginResult("empty", "No snippets yet")
            {
                Subtitle = "Add a line starting with ## and a name to snippets.txt",
            };
        }
        else
        {
            var ids = IdsOf(load.Snippets);
            var matches = SnippetMatcher.Match(load.Snippets, query.Text);
            if (matches.Count == 0)
                yield return new PluginResult("none", "No snippets match");

            foreach (var index in matches.Take(MaxRows))
            {
                ct.ThrowIfCancellationRequested();
                yield return Row(ids[index], load.Snippets[index]);
            }

            if (matches.Count > MaxRows)
                yield return new PluginResult("more", $"{matches.Count - MaxRows} more — type more to narrow");
        }

        // Ignis refuses to open a file that does not exist (the plugin could not make it): no action then.
        yield return File.Exists(_store.FilePath)
            ? new PluginResult("edit", "Edit snippets")
            {
                Subtitle = "Opens snippets.txt",
                Actions = [PluginAction.Open(_store.FilePath, "Edit snippets")],
            }
            : new PluginResult("edit", "Edit snippets") { Subtitle = "snippets.txt does not exist and could not be made" };
    }

    private static PluginResult Row(string id, Snippet snippet)
    {
        if (snippet.Text.Length == 0)
            return new PluginResult(id, snippet.Name) { Subtitle = "Empty snippet" };

        if (EncodedSize(snippet.Text) > MaxMessageBytes)
            return new PluginResult(id, snippet.Name)
            {
                Subtitle = $"Too large to paste or copy ({snippet.Text.Length.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} characters)",
            };

        // A text that is large once written as JSON is copied by the plugin: the result must stay small.
        var copy = EncodedSize(snippet.Text) <= MaxBuiltInCopyBytes
            ? PluginAction.Copy(snippet.Text)
            : PluginAction.Custom("copy", "Copy");
        return new PluginResult(id, snippet.Name)
        {
            Subtitle = Shorten(FirstLine(snippet.Text), MaxSubtitleLength),
            PreviewText = Shorten(snippet.Text, MaxPreviewLength),
            Actions =
            [
                // Ignis must hide first: the paste goes to the window that was in front.
                PluginAction.Custom("paste", "Paste") with { IsDefault = true, HideAtOnce = true },
                copy with { Shortcut = "Alt+C" },
            ],
        };
    }

    /// <summary>
    /// A row's id is made from the snippet itself, so a list that is still shown after the file changed, or after the
    /// plugin restarted, never points at another snippet. "-2", "-3" tell identical snippets apart, in file order.
    /// </summary>
    internal static string[] IdsOf(IReadOnlyList<Snippet> snippets)
    {
        var ids = new string[snippets.Count];
        var seen = new Dictionary<string, int>();
        for (var i = 0; i < ids.Length; i++)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(snippets[i].Name + "\0" + snippets[i].Text));
            var id = "h" + Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
            seen[id] = seen.GetValueOrDefault(id) + 1;
            ids[i] = seen[id] == 1 ? id : id + "-" + seen[id];
        }

        return ids;
    }

    private static string FirstLine(string text)
    {
        var end = text.IndexOf('\r');
        return end < 0 ? text : text[..end];
    }

    /// <summary>At most <paramref name="max"/> characters, the "…" included; a longer text ends with "…" and never splits a surrogate pair.</summary>
    internal static string Shorten(string text, int max)
    {
        if (text.Length <= max)
            return text;
        var length = char.IsHighSurrogate(text[max - 2]) ? max - 2 : max - 1;
        return text[..length] + "…";
    }

    /// <summary>What the text takes in a result's JSON, which writes every non-ASCII character as 6 bytes.</summary>
    internal static int EncodedSize(string text)
    {
        long size = 0;
        foreach (var c in text)
            size += c switch
            {
                '"' or '\\' or '\r' or '\n' or '\t' => 2,
                < ' ' => 6,
                > '~' => 6,
                // The default JSON encoder also writes these as \uXXXX.
                '<' or '>' or '&' or '\'' or '+' or '`' => 6,
                _ => 1,
            };
        return (int)Math.Min(size, int.MaxValue);
    }

    public async Task<ActionOutcome> InvokeAsync(PluginActionRequest request, CancellationToken ct)
    {
        if (request.ActionId is not ("paste" or "copy"))
            return ActionOutcome.KeepWindowOpen;

        await StartLoadingAsync().ConfigureAwait(false);
        var snippets = _store!.Get().Snippets;
        var index = request.ResultId is null ? -1 : Array.IndexOf(IdsOf(snippets), request.ResultId);
        if (index < 0)
        {
            // The snippet was edited or removed since the list was shown: never another one in its place.
            _logger?.Info("A snippet was asked for that is no longer in the file.");
            throw new SnippetActionException("The snippet is no longer in the file.");
        }

        var text = snippets[index].Text;
        if (EncodedSize(text) > MaxMessageBytes)
        {
            _logger?.Warn("A snippet is too large for a host message.");
            throw new SnippetActionException("The snippet is too large to paste or copy.");
        }

        if (request.ActionId == "copy")
            await HostCallAsync(() => _host!.SetClipboardTextAsync(text, ct), "The snippet could not be copied").ConfigureAwait(false);
        else
            await HostCallAsync(() => _host!.PasteAsync(text, ct), "The snippet could not be pasted").ConfigureAwait(false);
        return ActionOutcome.Hide;
    }

    /// <summary>
    /// A refused or failed call fails the action, so Ignis shows its own notice. The clipboard is not touched as a
    /// fallback, and the log has the exception type and code only, never the snippet.
    /// </summary>
    private async Task HostCallAsync(Func<Task> call, string message)
    {
        try
        {
            await call().ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger?.Warn(message + ": " + e.GetType().Name + (e is PluginHostException h ? " (code " + h.Code + ")" : ""));
            throw new SnippetActionException(message + ".");
        }
    }
}

/// <summary>An action that did not do what it was asked: Ignis shows its own "could not be done" notice.</summary>
internal sealed class SnippetActionException(string message) : Exception(message);
