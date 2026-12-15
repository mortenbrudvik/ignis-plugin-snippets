using System.Reflection;
using Ignis.Plugins.Protocol;
using Ignis.Plugins.Sdk;
using Shouldly;

namespace Ignis.Plugin.Snippets.Tests;

public sealed class SnippetsPluginTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ignis-sn-" + Guid.NewGuid().ToString("N"));
    private readonly FakeHost _host = new();
    private readonly RecordingLogger _log = new();

    public SnippetsPluginTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private string FilePath => Path.Combine(_dir, "snippets.txt");

    private SnippetsPlugin Plugin(string? content = null)
    {
        if (content is not null)
            File.WriteAllText(FilePath, content);
        var plugin = new SnippetsPlugin(new SnippetStore(_dir), _host, _log);
        plugin.Start();
        return plugin;
    }

    private static async Task<List<PluginResult>> Query(SnippetsPlugin plugin, string text)
    {
        var rows = new List<PluginResult>();
        await foreach (var row in plugin.QueryAsync(new PluginQuery(text, "sn", "typing"), CancellationToken.None))
            rows.Add(row);
        return rows;
    }

    // The SDK keeps a built-in action's kind and payload internal; the wire format is what Ignis reads.
    private static string? Internal(PluginAction action, string name) =>
        (string?)typeof(PluginAction).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(action);

    private const string Basic = "## sig\nBest regards\nMorten\n## addr\nMain Street 1\n";

    [Fact]
    public async Task First_use_lists_the_two_examples_and_the_Edit_row_last()
    {
        var plugin = Plugin();

        var rows = await Query(plugin, "");

        rows.Select(r => r.Title).ShouldBe(["sig", "addr", "Edit snippets"]);
        File.Exists(FilePath).ShouldBeTrue();
    }

    [Fact]
    public async Task Rows_show_the_name_the_first_line_and_the_whole_text_as_preview()
    {
        var rows = await Query(Plugin(Basic), "");

        rows[0].Title.ShouldBe("sig");
        rows[0].Subtitle.ShouldBe("Best regards");
        rows[0].PreviewText.ShouldBe("Best regards\r\nMorten");
    }

    [Fact]
    public async Task A_long_first_line_is_shortened_and_a_long_text_has_a_capped_preview()
    {
        var text = new string('a', 500) + "\n" + new string('b', 30_000);
        var rows = await Query(Plugin("## big\n" + text + "\n"), "");

        rows[0].Subtitle!.Length.ShouldBeLessThanOrEqualTo(SnippetsPlugin.MaxSubtitleLength);
        rows[0].Subtitle!.ShouldEndWith("…");
        rows[0].PreviewText!.Length.ShouldBeLessThanOrEqualTo(SnippetsPlugin.MaxPreviewLength);
        rows[0].PreviewText!.ShouldEndWith("…");
    }

    [Fact]
    public void Shortening_never_splits_an_emoji()
    {
        var text = new string('a', 98) + "\U0001F600\U0001F600";

        var shortened = SnippetsPlugin.Shorten(text, 100);

        shortened.ShouldBe(new string('a', 98) + "…");
        SnippetsPlugin.Shorten("short", 100).ShouldBe("short");
    }

    [Fact]
    public async Task The_actions_are_Paste_by_default_then_Copy_on_Alt_C()
    {
        var row = (await Query(Plugin(Basic), ""))[0];

        row.Actions.Count.ShouldBe(2);
        Internal(row.Actions[0], "Title").ShouldBe("Paste");
        row.Actions[0].IsDefault.ShouldBeTrue();
        // Ignis must hide first: the paste goes to the window that was in front.
        row.Actions[0].HideAtOnce.ShouldBeTrue();
        Internal(row.Actions[1], "Title").ShouldBe("Copy");
        row.Actions[1].Shortcut.ShouldBe("Alt+C");
        Internal(row.Actions[1], "Kind").ShouldBe("copy");
        Internal(row.Actions[1], "Text").ShouldBe("Best regards\r\nMorten");
    }

    [Fact]
    public async Task Paste_sends_the_exact_text_to_the_previous_window()
    {
        var plugin = Plugin(Basic);
        var rows = await Query(plugin, "");
        var paste = rows[1].Actions[0];

        var outcome = await plugin.InvokeAsync(new PluginActionRequest(rows[1].Id, ActionIdOf(paste)), CancellationToken.None);

        _host.Pasted.ShouldBe(["Main Street 1"]);
        outcome.ShouldBe(ActionOutcome.Hide);
    }

    [Fact]
    public async Task A_paste_Ignis_refuses_is_logged_and_does_not_throw()
    {
        var plugin = Plugin(Basic);
        var rows = await Query(plugin, "");
        _host.PasteFails = new PluginHostException(4, "no window");

        var outcome = await plugin.InvokeAsync(new PluginActionRequest(rows[0].Id, ActionIdOf(rows[0].Actions[0])), CancellationToken.None);

        outcome.ShouldBe(ActionOutcome.Hide);
        _log.Lines.ShouldContain(l => l.Contains("could not be pasted"));
        _log.Lines.ShouldNotContain(l => l.Contains("Morten"));
        // Copying is what is left, so the text can be pasted by hand.
        _host.Copied.ShouldBe(["Best regards\r\nMorten"]);
    }

    [Fact]
    public async Task Paste_of_a_snippet_that_is_gone_does_nothing()
    {
        var plugin = Plugin(Basic);
        var rows = await Query(plugin, "");
        Rewrite("## other\nx\n");

        await plugin.InvokeAsync(new PluginActionRequest(rows[1].Id, "paste"), CancellationToken.None);

        _host.Pasted.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_snippet_with_no_text_has_no_actions()
    {
        var rows = await Query(Plugin("## empty\n## full\nx\n"), "");

        rows[0].Title.ShouldBe("empty");
        rows[0].Actions.ShouldBeEmpty();
        rows[1].Actions.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_text_too_large_to_send_in_a_result_is_copied_by_the_plugin_instead()
    {
        // Every one of these characters is 6 bytes in the JSON a result is sent as.
        var text = new string('é', 60_000);
        var plugin = Plugin("## wide\n" + text + "\n");
        var row = (await Query(plugin, ""))[0];

        Internal(row.Actions[1], "Title").ShouldBe("Copy");
        Internal(row.Actions[1], "Kind").ShouldBeNull();

        await plugin.InvokeAsync(new PluginActionRequest(row.Id, ActionIdOf(row.Actions[1])), CancellationToken.None);

        _host.Copied.ShouldBe([text]);
    }

    [Fact]
    public async Task A_search_lists_name_matches_first_then_text_matches_and_the_Edit_row_stays_last()
    {
        var plugin = Plugin("## letter\nsee my address\n## address\nMain Street\n## home addr\nx\n");

        var rows = await Query(plugin, "addr");

        rows.Select(r => r.Title).ShouldBe(["address", "home addr", "letter", "Edit snippets"]);
    }

    [Fact]
    public async Task A_search_with_no_match_says_so_and_still_has_the_Edit_row()
    {
        var rows = await Query(Plugin(Basic), "zzz");

        rows.Select(r => r.Title).ShouldBe(["No snippets match", "Edit snippets"]);
        rows[0].Actions.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_file_with_no_snippets_says_how_to_add_one()
    {
        var rows = await Query(Plugin("just a note\n"), "");

        rows.Select(r => r.Title).ShouldBe(["No snippets yet", "Edit snippets"]);
        rows[0].Subtitle.ShouldNotBeNull().ShouldContain("##");
    }

    [Fact]
    public async Task The_Edit_row_opens_the_file()
    {
        var rows = await Query(Plugin(Basic), "");

        var edit = rows[^1];
        edit.Actions.ShouldHaveSingleItem();
        Internal(edit.Actions[0], "Kind").ShouldBe("open");
        Internal(edit.Actions[0], "Target").ShouldBe(FilePath);
    }

    [Fact]
    public async Task A_changed_file_is_read_again_on_the_next_query()
    {
        var plugin = Plugin(Basic);
        (await Query(plugin, "")).Count.ShouldBe(3);

        Rewrite("## one\n1\n## two\n2\n## three\n3\n");

        (await Query(plugin, "")).Select(r => r.Title).ShouldBe(["one", "two", "three", "Edit snippets"]);
    }

    [Fact]
    public async Task An_unreadable_file_is_one_row_and_the_Edit_row()
    {
        File.WriteAllText(FilePath, Basic);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var plugin = new SnippetsPlugin(new SnippetStore(_dir), _host, _log);
            plugin.Start();
            var rows = await Query(plugin, "");

            rows.Count.ShouldBe(2);
            rows[0].Title.ShouldBe("Snippets can't be read");
            rows[0].Subtitle.ShouldNotBeNullOrEmpty();
            rows[0].Actions.ShouldBeEmpty();
            rows[1].Title.ShouldBe("Edit snippets");
        }
    }

    [Fact]
    public async Task A_file_that_is_too_large_is_one_row_and_the_Edit_row()
    {
        var rows = await Query(Plugin("## big\n" + new string('x', 1_100_000)), "");

        rows.Select(r => r.Title).ShouldBe(["Snippets can't be read", "Edit snippets"]);
        rows[0].Subtitle.ShouldNotBeNull().ShouldContain("1 MB");
    }

    [Fact]
    public async Task The_plugin_never_writes_to_an_existing_file()
    {
        var plugin = Plugin(Basic);
        var before = File.GetLastWriteTimeUtc(FilePath);

        await Query(plugin, "");
        await Query(plugin, "sig");

        File.ReadAllText(FilePath).ShouldBe(Basic);
        File.GetLastWriteTimeUtc(FilePath).ShouldBe(before);
    }

    [Fact]
    public async Task A_query_that_comes_before_the_background_load_ends_waits_for_it()
    {
        File.WriteAllText(FilePath, Basic);
        var plugin = new SnippetsPlugin(new SnippetStore(_dir), _host, _log);

        await plugin.StartLoadingAsync();
        var rows = await Query(plugin, "");

        rows.Select(r => r.Title).ShouldBe(["sig", "addr", "Edit snippets"]);
    }

    [Fact]
    public async Task Duplicate_names_both_show_in_file_order()
    {
        var rows = await Query(Plugin("## hi\nfirst\n## hi\nsecond\n"), "hi");

        rows.Select(r => r.Subtitle).Take(2).ShouldBe(["first", "second"]);
    }

    private void Rewrite(string content)
    {
        File.WriteAllText(FilePath, content);
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddMinutes(10));
    }

    // The custom actions' ids are what the plugin gets back; the SDK keeps them internal.
    private static string ActionIdOf(PluginAction action) => Internal(action, "Id")!;

    private sealed class FakeHost : IHostCalls
    {
        public List<string> Pasted { get; } = [];
        public List<string> Copied { get; } = [];
        public Exception? PasteFails { get; set; }

        public Task PasteAsync(string text, CancellationToken ct)
        {
            if (PasteFails is { } e)
                return Task.FromException(e);
            Pasted.Add(text);
            return Task.CompletedTask;
        }

        public Task SetClipboardTextAsync(string text, CancellationToken ct)
        {
            Copied.Add(text);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLogger : IPluginLogger
    {
        public List<string> Lines { get; } = [];
        public void Debug(string message) => Lines.Add(message);
        public void Info(string message) => Lines.Add(message);
        public void Warn(string message, Exception? exception = null) => Lines.Add(message + exception?.Message);
        public void Error(string message, Exception? exception = null) => Lines.Add(message + exception?.Message);
    }
}
