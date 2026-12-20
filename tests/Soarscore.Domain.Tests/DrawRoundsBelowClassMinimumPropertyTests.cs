// Drawing or prescribing fewer rounds than the class's resolved MinRounds is allowed but advised:
// exactly one roundsBelowClassMinimum entry, on the Result and on the PhaseDrawn event, and the
// schedule itself is untouched. Synthetic class; MinRounds literal 1..8 or an unbound parameter.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

public class DrawRoundsBelowClassMinimumPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private static readonly ImmutableArray<Parameter> MinRoundsParameter = [new Parameter { Name = "mr" }];

    // minRounds null means "an unbound parameter": it never resolves, so it never warns or refuses.
    private static readonly Gen<(int rounds, int? minRounds)> Cases =
        from rounds in Gen.Int[1, 8]
        from minRounds in Gen.OneOf<int?>(null, 1, 2, 3, 4, 5, 6, 7, 8)
        select (rounds, minRounds);

    private static Competition Undrawn(int? minRounds) =>
        minRounds is { } m
            ? FinaliseValidityPropertyTests.BuildUndrawnCompetition(m, null)
            : FinaliseValidityPropertyTests.BuildUndrawnCompetition(NumberOrParam.Param("mr"), null, MinRoundsParameter);

    private static string Position((int rounds, int? minRounds) c) =>
        c.minRounds is not { } m ? "unbound" : c.rounds.CompareTo(m) switch { < 0 => "below", 0 => "at", _ => "above" };

    [Fact]
    public void The_generator_reaches_below_at_and_above_the_minimum_and_an_unbound_minimum()
    {
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        Cases.Sample(c => seen[Position(c)] = true);

        seen.Keys.Should().BeEquivalentTo("unbound", "below", "at", "above");
    }

    [Fact]
    public void DrawPhase_succeeds_with_the_same_rounds_and_groups_and_one_advisory_exactly_when_rounds_are_below_a_resolved_MinRounds()
    {
        Cases.Sample(c =>
        {
            var competition = Undrawn(c.minRounds);
            var drawn = competition.DrawPhase(c.rounds, [.. Enumerable.Repeat("A", c.rounds)], Now);

            drawn.IsSuccess.Should().BeTrue($"{drawn.Code}: {drawn.Message}");
            AssertScheduleUntouched(drawn.Value.Rounds, c.rounds, competition);
            AssertAdvisory(drawn.Advisories, drawn.Value.Warnings, c, "drawPhase.roundsBelowClassMinimum");
        });
    }

    [Fact]
    public void PrescribeDraw_succeeds_with_the_same_rounds_and_groups_and_one_advisory_exactly_when_rounds_are_below_a_resolved_MinRounds()
    {
        Cases.Sample(c =>
        {
            var competition = Undrawn(c.minRounds);
            var field = competition.Competitors.Select(x => x.Id).ToList();
            var rounds = Enumerable.Repeat(new PrescribedRound("A", [new PrescribedGroup(field)]), c.rounds).ToList();
            var prescribed = competition.PrescribeDraw(rounds, "CD", Now);

            prescribed.IsSuccess.Should().BeTrue($"{prescribed.Code}: {prescribed.Message}");
            AssertScheduleUntouched(prescribed.Value.Rounds, c.rounds, competition);
            AssertAdvisory(prescribed.Advisories, prescribed.Value.Warnings, c, "prescribeDraw.roundsBelowClassMinimum");
        });
    }

    private static void AssertScheduleUntouched(ImmutableArray<Round> rounds, int expectedRounds, Competition competition)
    {
        rounds.Should().HaveCount(expectedRounds);
        rounds.Should().OnlyContain(r => r.TaskRounds.Single().Groups.Single().CompetitorRefs.Length == competition.Competitors.Length);
    }

    private static void AssertAdvisory(
        IReadOnlyList<Advisory> advisories, IReadOnlyList<Advisory>? warnings, (int rounds, int? minRounds) c, string code)
    {
        var expected = c.minRounds is { } m && c.rounds < m ? 1 : 0;

        advisories.Count(a => a.Code == code).Should().Be(expected);
        (warnings ?? []).Count(a => a.Code == code).Should().Be(expected);
        // No other advisory rides along, so the count of new entries is exactly one or none.
        advisories.Should().HaveCount(expected);
        (warnings ?? []).Should().HaveCount(expected);
    }
}
