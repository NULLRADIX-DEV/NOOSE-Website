using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class TestQuestionDrawTests
{
    private static readonly Dictionary<string, int> NoneSeen = new();

    private static List<DrawCandidate> Pool(string category, int count, string prefix)
        => Enumerable.Range(1, count).Select(i => new DrawCandidate($"{prefix}{i}", category, true)).ToList();

    [Fact]
    public void Draws_the_requested_count_per_rule_in_rule_order()
    {
        var pool = Pool("Recht", 30, "r").Concat(Pool("Logik", 10, "l")).ToList();

        var drawn = TestQuestionDraw.Draw(pool, [new("Recht", 8), new("Logik", 3)], NoneSeen, new Random(1));

        Assert.Equal(11, drawn.Count);
        Assert.All(drawn.Take(8), id => Assert.StartsWith("r", id));
        Assert.All(drawn.Skip(8), id => Assert.StartsWith("l", id));
        Assert.Equal(drawn.Count, drawn.Distinct().Count());
    }

    [Fact]
    public void A_short_category_hands_out_what_it_has()
    {
        var drawn = TestQuestionDraw.Draw(Pool("Interaktiv", 9, "i"), [new("Interaktiv", 10)], NoneSeen, new Random(2));

        Assert.Equal(9, drawn.Count);
    }

    [Fact]
    public void Categories_match_ignoring_case_and_spaces()
    {
        var drawn = TestQuestionDraw.Draw(Pool("DVO", 5, "d"), [new(" dvo ", 2)], NoneSeen, new Random(3));

        Assert.Equal(2, drawn.Count);
    }

    [Fact]
    public void Questions_without_a_key_or_category_are_never_drawn()
    {
        List<DrawCandidate> pool =
        [
            new("ok", "Logik", true),
            new("nokey", "Logik", false),
            new("nocat", null, true),
        ];

        for (var seed = 0; seed < 50; seed++)
        {
            Assert.Equal(new[] { "ok" }, TestQuestionDraw.Draw(pool, [new("Logik", 5)], NoneSeen, new Random(seed)));
        }
    }

    [Fact]
    public void An_empty_category_draws_from_every_keyed_question_after_the_others()
    {
        List<DrawCandidate> pool = [.. Pool("Recht", 3, "r"), new("free", null, true), new("nokey", null, false)];

        for (var seed = 0; seed < 30; seed++)
        {
            var drawn = TestQuestionDraw.Draw(pool, [new("", 10), new("Recht", 1)], NoneSeen, new Random(seed));

            Assert.Equal(4, drawn.Count);
            Assert.StartsWith("r", drawn[0]);
            Assert.Contains("free", drawn);
            Assert.DoesNotContain("nokey", drawn);
        }
        Assert.Equal(4, TestQuestionDraw.Available(pool, " "));
        Assert.Equal(3, TestQuestionDraw.Available(pool, "recht"));
    }

    [Fact]
    public void Unknown_category_and_zero_count_draw_nothing()
    {
        var pool = Pool("Recht", 5, "r");

        Assert.Empty(TestQuestionDraw.Draw(pool, [new("Logik", 3), new("Recht", 0)], NoneSeen, new Random(4)));
    }

    [Fact]
    public void A_test_without_a_draw_brings_every_point()
    {
        List<(DrawCandidate, int)> pool = [(new("a", "Recht", true), 2), (new("b", null, false), 5)];

        Assert.Equal(new DrawWorth(2, 7, 7), TestQuestionDraw.Worth(pool, []));
    }

    [Fact]
    public void A_draw_from_the_whole_pool_is_worth_its_questions_only()
    {
        var pool = Pool("Recht", 500, "r").Select(q => (q, 1)).ToList();

        Assert.Equal(new DrawWorth(75, 75, 75), TestQuestionDraw.Worth(pool, [new("", 75)]));
    }

    [Fact]
    public void Every_possible_draw_lies_within_the_worth_of_its_rules()
    {
        // points differ inside each category, one question has no key
        List<(DrawCandidate Question, int Points)> pool =
        [
            .. Pool("Recht", 6, "r").Select((q, i) => (q, i + 1)),
            .. Pool("Logik", 3, "l").Select((q, i) => (q, 2 * i)),
            (new("frei", null, true), 9),
            (new("nokey", "Recht", false), 50),
        ];
        DrawRuleSpec[] rules = [new("", 2), new("Recht", 2), new("Logik", 5)];

        var worth = TestQuestionDraw.Worth(pool, rules);

        // three of Logik, two of Recht, two of what is left
        Assert.Equal(new DrawWorth(7, 6 + 3 + 3 + 4, 6 + 11 + 9 + 4), worth);
        for (var seed = 0; seed < 200; seed++)
        {
            var drawn = TestQuestionDraw.Draw(pool.Select(q => q.Question), rules, NoneSeen, new Random(seed));
            Assert.Equal(worth.Count, drawn.Count);
            Assert.InRange(pool.Where(q => drawn.Contains(q.Question.Id)).Sum(q => q.Points), worth.Least, worth.Most);
        }
    }

    [Fact]
    public void A_seen_question_comes_up_far_less_often()
    {
        var pool = Pool("Recht", 10, "r");
        var seen = new Dictionary<string, int> { ["r1"] = 1, ["r2"] = 2 };
        var random = new Random(42);
        var hits = new Dictionary<string, int>();

        for (var run = 0; run < 10_000; run++)
        {
            foreach (var id in TestQuestionDraw.Draw(pool, [new("Recht", 1)], seen, random))
            {
                hits[id] = hits.GetValueOrDefault(id) + 1;
            }
        }

        // quarter, ninth
        var fresh = hits.GetValueOrDefault("r5");
        Assert.InRange(hits.GetValueOrDefault("r1"), fresh / 6, fresh / 2);
        Assert.InRange(hits.GetValueOrDefault("r2"), fresh / 15, fresh / 5);
    }

    [Fact]
    public void Weight_drops_with_every_earlier_attempt()
    {
        Assert.Equal(1.0, TestQuestionDraw.Weight(0));
        Assert.Equal(0.25, TestQuestionDraw.Weight(1));
        Assert.True(TestQuestionDraw.Weight(3) < TestQuestionDraw.Weight(2));
    }
}
