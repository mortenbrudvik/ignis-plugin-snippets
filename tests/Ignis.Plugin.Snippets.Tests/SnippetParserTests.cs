using Shouldly;

namespace Ignis.Plugin.Snippets.Tests;

public class SnippetParserTests
{
    [Fact]
    public void A_header_line_starts_a_snippet_and_the_lines_after_it_are_its_text()
    {
        var list = SnippetParser.Parse("## sig\nBest regards\nMorten\n## addr\nMain Street 1\n");

        list.ShouldBe([new Snippet("sig", "Best regards\r\nMorten"), new Snippet("addr", "Main Street 1")]);
    }

    [Fact]
    public void Lines_before_the_first_header_are_comments()
    {
        var list = SnippetParser.Parse("This file holds snippets.\n## not a header? yes it is\nbody\n");

        list.ShouldBe([new Snippet("not a header? yes it is", "body")]);
    }

    [Fact]
    public void A_file_without_a_header_has_no_snippets()
    {
        SnippetParser.Parse("only comments\nand more\n").ShouldBeEmpty();
        SnippetParser.Parse("").ShouldBeEmpty();
    }

    [Fact]
    public void One_blank_line_after_the_header_and_one_before_the_next_are_dropped()
    {
        var list = SnippetParser.Parse("## a\n\ntext\n\n## b\n\n\ntwo blanks\n\n\n");

        list[0].Text.ShouldBe("text");
        // Only one blank line is trimmed at each end; the rest belong to the text.
        list[1].Text.ShouldBe("\r\ntwo blanks\r\n");
    }

    [Fact]
    public void Inner_blank_lines_and_indentation_are_kept()
    {
        var list = SnippetParser.Parse("## code\n  if (x)\n\n    y();\n");

        list.ShouldHaveSingleItem().Text.ShouldBe("  if (x)\r\n\r\n    y();");
    }

    [Fact]
    public void Two_hashes_without_a_space_are_text()
    {
        var list = SnippetParser.Parse("## tags\n##hashtag\n##\n#one\n");

        list.ShouldHaveSingleItem().Text.ShouldBe("##hashtag\r\n##\r\n#one");
    }

    [Fact]
    public void An_empty_body_is_an_empty_text()
    {
        var list = SnippetParser.Parse("## empty\n## next\nx\n## last");

        list.Select(s => s.Text).ShouldBe(["", "x", ""]);
    }

    [Fact]
    public void CRLF_and_LF_files_give_the_same_snippets()
    {
        var lf = SnippetParser.Parse("## a\nl1\nl2\n\n## b\nx\n");
        var crlf = SnippetParser.Parse("## a\r\nl1\r\nl2\r\n\r\n## b\r\nx\r\n");

        crlf.ShouldBe(lf);
        lf[0].Text.ShouldBe("l1\r\nl2");
    }

    [Fact]
    public void Duplicate_names_are_both_kept_in_file_order()
    {
        var list = SnippetParser.Parse("## hi\nfirst\n## hi\nsecond\n");

        list.Select(s => s.Text).ShouldBe(["first", "second"]);
    }

    [Fact]
    public void The_name_is_trimmed()
    {
        var list = SnippetParser.Parse("##   spaced   \nx\n");

        list.ShouldBe([new Snippet("spaced", "x")]);
    }

    [Fact]
    public void A_header_needs_the_hashes_at_the_start_of_the_line()
    {
        var list = SnippetParser.Parse("## a\n ## indented\n");

        list.ShouldHaveSingleItem().Text.ShouldBe(" ## indented");
    }

    [Fact]
    public void A_header_line_without_a_name_is_text_not_a_snippet()
    {
        // A snippet needs a name: "##", "## " and "##<tab>" (editors strip a trailing space) are ordinary lines.
        var list = SnippetParser.Parse("## a\nx\n##\ny\n## \nz\n##\t\nw\n");

        list.ShouldBe([new Snippet("a", "x\r\n##\r\ny\r\n## \r\nz\r\n##\t\r\nw")]);
    }

    [Fact]
    public void A_nameless_header_before_the_first_snippet_is_a_note()
    {
        SnippetParser.Parse("## \nnote\n## a\nx\n").ShouldBe([new Snippet("a", "x")]);
    }

    [Fact]
    public void A_tab_after_the_hashes_is_as_good_as_a_space()
    {
        SnippetParser.Parse("##\ttabbed\nx\n").ShouldBe([new Snippet("tabbed", "x")]);
    }
}