using Shouldly;

namespace Ignis.Plugin.Snippets.Tests;

public sealed class SnippetStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ignis-sn-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, true);
    }

    private string File_ => Path.Combine(_dir, "snippets.txt");

    [Fact]
    public void The_first_use_creates_the_file_with_an_explanation_and_two_examples()
    {
        var load = new SnippetStore(_dir).Get();

        File.Exists(File_).ShouldBeTrue();
        load.Error.ShouldBeNull();
        load.Snippets.Select(s => s.Name).ShouldBe(["sig", "addr"]);
        load.Snippets[0].Text.ShouldContain("\r\n");
        var text = File.ReadAllText(File_);
        text.ShouldStartWith("# ");
        text.ShouldContain("## ");
        text.ShouldContain("\r\n");
    }

    [Fact]
    public void An_existing_file_is_never_overwritten()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "mine\n## only\ntext\n");

        var load = new SnippetStore(_dir).Get();

        File.ReadAllText(File_).ShouldBe("mine\n## only\ntext\n");
        load.Snippets.ShouldBe([new Snippet("only", "text")]);
    }

    [Fact]
    public void An_existing_empty_file_stays_empty()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "");

        var load = new SnippetStore(_dir).Get();

        new FileInfo(File_).Length.ShouldBe(0);
        load.Snippets.ShouldBeEmpty();
        load.Error.ShouldBeNull();
    }

    [Fact]
    public void A_changed_file_is_read_again_and_an_unchanged_one_is_not()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "## a\none\n");
        var store = new SnippetStore(_dir);
        var first = store.Get();
        store.Get().ShouldBeSameAs(first);

        File.WriteAllText(File_, "## a\ntwo\n## b\nx\n");
        File.SetLastWriteTimeUtc(File_, DateTime.UtcNow.AddMinutes(5));

        store.Get().Snippets.Select(s => s.Text).ShouldBe(["two", "x"]);
    }

    [Fact]
    public void A_deleted_file_is_made_again()
    {
        var store = new SnippetStore(_dir);
        store.Get();
        File.Delete(File_);

        store.Get().Snippets.Select(s => s.Name).ShouldBe(["sig", "addr"]);
        File.Exists(File_).ShouldBeTrue();
    }

    [Fact]
    public void A_file_over_the_limit_is_an_error_and_is_not_read()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "## big\n" + new string('x', (int)SnippetStore.MaxFileBytes));

        var load = new SnippetStore(_dir).Get();

        load.Snippets.ShouldBeEmpty();
        load.Error.ShouldNotBeNull().ShouldContain("1 MB");
    }

    [Fact]
    public void A_file_another_program_holds_is_an_error_until_it_is_released()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "## a\nx\n");
        var store = new SnippetStore(_dir);

        using (new FileStream(File_, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var locked = store.Get();
            locked.Snippets.ShouldBeEmpty();
            locked.Error.ShouldNotBeNull();
        }

        var after = store.Get();
        after.Error.ShouldBeNull();
        after.Snippets.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_folder_that_cannot_hold_the_file_is_an_error_not_a_crash()
    {
        // The data directory is a file, so neither the folder nor the file can be made.
        var blocker = Path.Combine(Path.GetTempPath(), "ignis-sn-file-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(blocker, "x");
        try
        {
            var load = new SnippetStore(Path.Combine(blocker, "sub")).Get();

            load.Snippets.ShouldBeEmpty();
            load.Error.ShouldNotBeNull();
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    [Fact]
    public void Non_ASCII_text_survives_the_round_trip()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "## hei\nGlad i deg, blåbær \U0001F600\n", new System.Text.UTF8Encoding(false));

        new SnippetStore(_dir).Get().Snippets.ShouldHaveSingleItem().Text.ShouldBe("Glad i deg, blåbær \U0001F600");
    }

    [Fact]
    public void A_file_saved_with_a_UTF8_byte_order_mark_reads_correctly()
    {
        // Notepad can save like this; the mark must not end up in the first header or the first snippet.
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "## hei\nGlad i deg, blåbær\n## second\nx\n", new System.Text.UTF8Encoding(true));
        File.ReadAllBytes(File_).Take(3).ShouldBe(new byte[] { 0xEF, 0xBB, 0xBF });

        var load = new SnippetStore(_dir).Get();

        load.Snippets.ShouldBe([new Snippet("hei", "Glad i deg, blåbær"), new Snippet("second", "x")]);
    }

    [Fact]
    public void The_first_run_file_is_written_beside_it_and_moved_into_place_whole()
    {
        string? atTheMove = null;
        var store = new SnippetStore(_dir)
        {
            BeforeFirstRunMove = temp =>
            {
                // Until the move there is no snippets.txt for a stopped plugin to leave half written.
                File.Exists(File_).ShouldBeFalse();
                atTheMove = File.ReadAllText(temp);
            },
        };

        store.Get();

        atTheMove.ShouldBe(SnippetStore.FirstRunText);
        File.ReadAllText(File_).ShouldBe(SnippetStore.FirstRunText);
        Directory.GetFiles(_dir).ShouldBe([File_]);
    }

    [Fact]
    public void A_file_that_appears_before_the_move_is_kept_and_no_temp_file_is_left()
    {
        var store = new SnippetStore(_dir)
        {
            BeforeFirstRunMove = _ => File.WriteAllText(File_, "## mine\nkept\n"),
        };

        var load = store.Get();

        File.ReadAllText(File_).ShouldBe("## mine\nkept\n");
        load.Snippets.ShouldBe([new Snippet("mine", "kept")]);
        Directory.GetFiles(_dir).ShouldBe([File_]);
    }
}
