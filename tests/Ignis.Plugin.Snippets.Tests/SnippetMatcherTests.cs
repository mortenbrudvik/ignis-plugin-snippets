using Shouldly;

namespace Ignis.Plugin.Snippets.Tests;

public class SnippetMatcherTests
{
    private static readonly IReadOnlyList<Snippet> List =
    [
        new("email work", "see you"),         // 0
        new("work address", "Main Street"),   // 1
        new("work", "x"),                     // 2
        new("signature", "Regards, work"),    // 3
        new("homework", "none"),              // 4
    ];

    [Fact]
    public void An_empty_query_lists_every_snippet_in_file_order()
    {
        SnippetMatcher.Match(List, "").ShouldBe([0, 1, 2, 3, 4]);
        SnippetMatcher.Match(List, "   ").ShouldBe([0, 1, 2, 3, 4]);
    }

    [Fact]
    public void Names_come_first_exact_then_word_start_then_contains_then_text()
    {
        // 2 exact; 0 and 1 start a word with "work" (file order); 4 contains it; 3 only has it in its text.
        SnippetMatcher.Match(List, "work").ShouldBe([2, 0, 1, 4, 3]);
    }

    [Fact]
    public void Matching_ignores_case()
    {
        SnippetMatcher.Match(List, "WORK").ShouldBe([2, 0, 1, 4, 3]);
    }

    [Fact]
    public void A_query_nothing_matches_gives_no_rows()
    {
        SnippetMatcher.Match(List, "zzz").ShouldBeEmpty();
    }

    [Fact]
    public void Equal_ranks_keep_file_order_for_duplicate_names()
    {
        IReadOnlyList<Snippet> dup = [new("hi", "a"), new("hi", "b")];

        SnippetMatcher.Match(dup, "hi").ShouldBe([0, 1]);
    }

    [Fact]
    public void A_query_with_a_space_matches_as_a_phrase()
    {
        SnippetMatcher.Match(List, "work add").ShouldBe([1]);
    }
}
