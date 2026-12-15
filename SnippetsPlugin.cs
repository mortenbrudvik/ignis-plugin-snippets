using System.Runtime.CompilerServices;
using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;

namespace Ignis.Plugin.Snippets;

/// <summary>
/// Snippets: <c>sn</c> lists and searches the snippets of snippets.txt, Enter pastes one. The file is the user's: it
/// is made once and never written again. No log line holds snippet text.
/// </summary>
public sealed class SnippetsPlugin : IQueryHandler, IActionHandler, IPluginStartup
{
    internal const int MaxRows = 100;
    internal const int MaxSubtitleLength = 100;
    internal const int MaxPreviewLength = 20_000;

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
            var matches = SnippetMatcher.Match(load.Snippets, query.Text);
            if (matches.Count == 0)
                yield return new PluginResult("none", "No snippets match");

            foreach (var index in matches.Take(MaxRows))
            {
                ct.ThrowIfCancellationRequested();
                yield return Row(index, load.Snippets[index]);
            }
        }

        yield return new PluginResult("edit", "Edit snippets")
        {
            Subtitle = "Opens snippets.txt",
            Actions = [PluginAction.Open(_store.FilePath, "Edit snippets")],
        };
    }

    private static PluginResult Row(int index, Snippet snippet)
    {
        var id = "s" + index;
        if (snippet.Text.Length == 0)
            return new PluginResult(id, snippet.Name) { Subtitle = "Empty snippet" };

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
        if (request.ResultId is not { Length: > 1 } id
            || id[0] != 's'
            || !int.TryParse(id.AsSpan(1), out var index)
            || index < 0 || index >= snippets.Count)
        {
            // The file changed since the list was shown.
            _logger?.Info("A snippet was asked for that is no longer in the file.");
            return ActionOutcome.Hide;
        }

        var text = snippets[index].Text;
        if (request.ActionId == "copy")
        {
            await TryAsync(() => _host!.SetClipboardTextAsync(text, ct), "The snippet could not be copied").ConfigureAwait(false);
            return ActionOutcome.Hide;
        }

        // Nothing to paste into, or Ignis refused: copying is what is left, so the user can paste it by hand.
        if (!await TryAsync(() => _host!.PasteAsync(text, ct), "The snippet could not be pasted").ConfigureAwait(false))
            await TryAsync(() => _host!.SetClipboardTextAsync(text, ct), "The snippet could not be copied").ConfigureAwait(false);
        return ActionOutcome.Hide;
    }

    private async Task<bool> TryAsync(Func<Task> call, string message)
    {
        try
        {
            await call().ConfigureAwait(false);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // The type and code only: never the snippet.
            _logger?.Warn(message + ": " + e.GetType().Name + (e is PluginHostException h ? " (code " + h.Code + ")" : ""));
            return false;
        }
    }
}
