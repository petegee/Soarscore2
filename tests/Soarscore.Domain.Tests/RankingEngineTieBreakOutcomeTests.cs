using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>
/// WI-2 of kanban/completed/operational-tie-break-resolution.md: the ranking
/// engine consumes recorded tie-break outcomes (D4). A halted group matching
/// an outcome (directive kind + exact competitor set, last wins) is ordered by
/// the recorded placing with dormant comparator rungs separating residual
/// recorded ties, and surfaces no PendingTieBreak; non-matching outcomes are
/// inert — today's behaviour verbatim.
/// </summary>
public class RankingEngineTieBreakOutcomeTests
{
    private static FinalCompetitorScore Score(
        string @ref, decimal score, decimal preDrop, decimal bestDropped = 0m, bool disqualified = false) =>
        new(@ref, score, preDrop, bestDropped, disqualified);

    private static ResolvedTieBreakOutcome Outcome(
        TieBreakDirective directive, params (string Ref, int Place)[] placings) =>
        new(directive, placings.ToImmutableDictionary(p => p.Ref, p => p.Place));

    private static TieBreakContext Context(
        ImmutableArray<TieBreakDirective> directives,
        ImmutableArray<ResolvedTieBreakOutcome> outcomes) =>
        new(directives, [], outcomes);

    [Fact]
    public void Matching_outcome_reorders_the_group_and_clears_pending()
    {
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("B", 1), ("A", 2))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["B"].Should().Be(1);
        result.Placings["A"].Should().Be(2);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Should().BeEmpty();
    }

    [Fact]
    public void Recorded_ties_are_separated_by_the_dormant_comparator()
    {
        // F3F.1.13's shape: classificationRounds first, bestDroppedScore
        // dormant behind it. The outcome leaves A and B tied; the dormant
        // rung orders them — A's higher dropped cell wins.
        var scores = new[]
        {
            Score("A", 1000m, 1050m, bestDropped: 100m),
            Score("B", 1000m, 1050m, bestDropped: 80m),
        }.ToImmutableArray();

        var context = Context(
            [new ClassificationRounds(), new BestDroppedScore()],
            [Outcome(new ClassificationRounds(), ("A", 1), ("B", 1))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(2);
        result.PendingTieBreaks.Should().BeEmpty();
    }

    [Fact]
    public void Recorded_ties_share_when_no_dormant_rungs_exist()
    {
        // F3K's shape: tiebreakFlyoff last, nothing dormant behind it. A and
        // B reach the fly-off tied on Score AND dropped cell; the outcome
        // leaves them tied, so they share the skipped place.
        var scores = new[]
        {
            Score("A", 1000m, 1100m, bestDropped: 100m),
            Score("B", 1000m, 1050m, bestDropped: 100m),
            Score("C", 1000m, 1050m, bestDropped: 80m),
            Score("D", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new BestDroppedScore(), new TieBreakFlyoff()],
            [Outcome(new TieBreakFlyoff(), ("A", 1), ("B", 1))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
        result.Placings["C"].Should().Be(3);
        result.Placings["D"].Should().Be(4);
        result.PendingTieBreaks.Should().BeEmpty();
    }

    [Fact]
    public void Supersession_two_matching_outcomes_last_wins()
    {
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [
                Outcome(new AdditionalFullRound(), ("A", 1), ("B", 2)),
                Outcome(new AdditionalFullRound(), ("B", 1), ("A", 2)),
            ]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["B"].Should().Be(1);
        result.Placings["A"].Should().Be(2);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Should().BeEmpty();
    }

    [Fact]
    public void Set_mismatch_is_inert()
    {
        // The outcome names {A, C} but the halted group is {A, B} (trap 3:
        // an outcome spanning the union matches neither group).
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("A", 1), ("C", 2))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Length.Should().Be(1);
        result.PendingTieBreaks[0].CompetitorRefs.Should().BeEquivalentTo("A", "B");
    }

    [Fact]
    public void Directive_mismatch_is_inert()
    {
        // A RulesAmendment-style context: the recorded fly-off outcome's kind
        // no longer matches the halt rung, so the tie surfaces as pending.
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new TieBreakFlyoff(), ("A", 1), ("B", 2))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Length.Should().Be(1);
        result.PendingTieBreaks[0].Directive.Should().BeOfType<AdditionalFullRound>();
    }

    [Fact]
    public void Group_span_and_outsiders_untouched()
    {
        // The tied group sits mid-field: the leader above and the trailer
        // below keep their places while the group resolves within its span.
        var scores = new[]
        {
            Score("Leader", 1100m, 1100m),
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 1000m, 1040m),
            Score("Trailer", 800m, 800m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("C", 1), ("B", 2), ("A", 3))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["Leader"].Should().Be(1);
        result.Placings["C"].Should().Be(2);
        result.Placings["B"].Should().Be(3);
        result.Placings["A"].Should().Be(4);
        result.Placings["Trailer"].Should().Be(5);
        result.PendingTieBreaks.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- I1–I5: surviving mutants

    [Fact]
    public void Superset_outcome_is_inert()
    {
        // I1: An outcome whose competitor-ref set is a STRICT SUPERSET of a
        // halted group's refs does not match — the tie surfaces as pending.
        // Trap 3 (union): outcome {A,B,C} against halted group {A,B}.
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("A", 1), ("B", 2), ("C", 3))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        // The superset outcome is inert: A and B still share place 1, pending.
        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Length.Should().Be(1);
        result.PendingTieBreaks[0].CompetitorRefs.Should().BeEquivalentTo("A", "B");
        result.PendingTieBreaks[0].Directive.Should().BeOfType<AdditionalFullRound>();
    }

    [Fact]
    public void Subset_outcome_is_inert()
    {
        // I2: An outcome whose competitor-ref set is a STRICT SUBSET of a
        // halted group's refs does not match — the tie surfaces as pending.
        // Outcome {A} against halted group {A,B}.
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
        }.ToImmutableArray();

        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("A", 1))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        // The subset outcome is inert: A and B still share place 1, pending.
        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(1);
        result.Placings["C"].Should().Be(3);
        result.PendingTieBreaks.Length.Should().Be(1);
        result.PendingTieBreaks[0].CompetitorRefs.Should().BeEquivalentTo("A", "B");
    }

    [Fact]
    public void Dq_reshapes_group_outcome_inert()
    {
        // I3: If a recorded outcome's group later loses a member via DQ, the
        // recomputed pending group is smaller and the outcome stops matching;
        // the tie re-surfaces as pending for the remaining members.
        // Trap 4: outcome recorded for {A,B,C}, then DQ C — {A,B} re-surfaces.
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 1000m, 1040m),
            Score("D", 900m, 900m),
        }.ToImmutableArray();

        // First: outcome recorded for {A,B,C} — resolves them.
        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("A", 1), ("B", 2), ("C", 3))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        result.Placings["A"].Should().Be(1);
        result.Placings["B"].Should().Be(2);
        result.Placings["C"].Should().Be(3);
        result.Placings["D"].Should().Be(4);
        result.PendingTieBreaks.Should().BeEmpty();

        // Now: DQ C — score becomes disqualified, recompute ranking with same outcome.
        var scoresWithDq = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 1000m, 1040m, disqualified: true),
            Score("D", 900m, 900m),
        }.ToImmutableArray();

        var resultDq = RankingEngine.Rank(scoresWithDq, null, null, context);

        // C is DQ'd, A and B are now tied again but the outcome {A,B,C} no longer
        // matches the group {A,B} — so {A,B} surfaces as pending at place 1.
        resultDq.Placings["A"].Should().Be(1);
        resultDq.Placings["B"].Should().Be(1);
        resultDq.Placings["D"].Should().Be(3); // C excluded from placings
        resultDq.PendingTieBreaks.Length.Should().Be(1);
        resultDq.PendingTieBreaks[0].CompetitorRefs.Should().BeEquivalentTo("A", "B");
        resultDq.PendingTieBreaks[0].Directive.Should().BeOfType<AdditionalFullRound>();
    }

    [Fact]
    public void Resolving_one_group_leaves_other_pending()
    {
        // I4: Resolving one pending tie group does not clear or alter other
        // groups' PendingTieBreak entries — each group is matched and resolved
        // independently.
        var scores = new[]
        {
            Score("A", 1000m, 1100m),
            Score("B", 1000m, 1050m),
            Score("C", 900m, 900m),
            Score("D", 900m, 900m),
            Score("E", 800m, 800m),
        }.ToImmutableArray();

        // Two halted groups: {A,B} at place 1, {C,D} at place 3.
        // Record outcome only for the first group (B first, A second).
        var context = Context(
            [new AdditionalFullRound()],
            [Outcome(new AdditionalFullRound(), ("B", 1), ("A", 2))]);

        var result = RankingEngine.Rank(scores, null, null, context);

        // First group resolved: B=1, A=2.
        result.Placings["B"].Should().Be(1);
        result.Placings["A"].Should().Be(2);
        // Second group {C,D} still pending at place 3.
        result.Placings["C"].Should().Be(3);
        result.Placings["D"].Should().Be(3);
        result.Placings["E"].Should().Be(5);

        result.PendingTieBreaks.Length.Should().Be(1);
        result.PendingTieBreaks[0].CompetitorRefs.Should().BeEquivalentTo("C", "D");
        result.PendingTieBreaks[0].Directive.Should().BeOfType<AdditionalFullRound>();
    }
}
