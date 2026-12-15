using System.Runtime.CompilerServices;
using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;

namespace Ignis.Plugin.Snippets;

public sealed class SnippetsPlugin : IQueryHandler, IActionHandler, IPluginStartup
{
    public SnippetsPlugin() { }
    internal const int MaxSubtitleLength = 100, MaxPreviewLength = 20_000;
    internal SnippetsPlugin(SnippetStore store, IHostCalls host, IPluginLogger? logger) { }
    internal Task StartLoadingAsync() => throw new NotImplementedException();
    internal void Start() => throw new NotImplementedException();
    public Task StartAsync(PluginContext context, CancellationToken ct) => throw new NotImplementedException();
    public IAsyncEnumerable<PluginResult> QueryAsync(PluginQuery query, CancellationToken ct) => throw new NotImplementedException();
    public Task<ActionOutcome> InvokeAsync(PluginActionRequest request, CancellationToken ct) => throw new NotImplementedException();
}
