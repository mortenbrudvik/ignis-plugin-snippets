namespace Ignis.Plugin.Snippets;

/// <summary>What the plugin asks Ignis to do; a seam so the tests need no running Ignis.</summary>
public interface IHostCalls
{
    Task PasteAsync(string text, CancellationToken ct);

    Task SetClipboardTextAsync(string text, CancellationToken ct);
}
