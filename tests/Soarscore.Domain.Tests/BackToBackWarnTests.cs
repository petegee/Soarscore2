// Back-to-back flying policy: the organiser's allow/prevent option and the
// draw's unavoidable-boundary warning. Mirrors ShouldMinimaWarnTests's style —
// a synthetic SHOULD-minimum definition forces the single-group shape where
// prevention is geometrically impossible, so the warn-through path is
// deterministic rather than seed-dependent.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class BackToBackWarnTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 9, 9, 0, 0, TimeSpan.Zero);

    private const int MinPerGroup = 6;

    private static readonly ImmutableArray<MetricDefinition> MetricDefs =
        [new MetricDefinition { Name = "flightTime", Kind = MeasuredKind.Number }];

    private static ClassDefinition SingleTaskShouldDefinition() => new()
    {
        Name = "Synthetic",
        Version = "1.0",
        Reflight = new ReflightRule
        {
            EntitledScores = ReflightSelection.Replacement,
            OthersScore = ReflightSelection.BetterOf,
        },
        Phases =
        [
            new PhaseDefinition
            {
                Ordinal = 1,
                Type = PhaseType.Preliminary,
                Validity = new ValidityRule { MinRounds = 1 },
                Tasks =
                [
                    new TaskDefinition
                    {
                        Code = "T",
                        Name = "Synthetic task",
                        Metrics = MetricDefs,
                        Flights = new LastFlight(),
                        Timing = new TaskTiming { Kind = WorkingTimeKind.Fixed, WorkingTime = 600 },
                        Group = new GroupConstraint { MinPerGroup = MinPerGroup, MinEnforcement = MinEnforcement.Should },
                        Normalise = new Normalisation
                        {
                            Direction = NormalisationDirection.HigherIsBetter, WinnerScore = 1000,
                        },
                        Score = [new RateTerm { MetricRef = "flightTime", Rate = 1 }],
                    },
                ],
            },
        ],
    };

    private static Competition CompetitionAdopting(ClassDefinition definition, int competitorCount)
    {
        var adoptedRules = new AdoptedRules
        {
            Definition = definition,
            SourceClassId = "content-hash-synthetic",
            SourceVersion = definition.Version,
            AdoptedAt = Now,
        };
        var created = new CompetitionCreated(
            CompetitionId.New(), "Back-To-Back Test Comp", "Nowhere",
            new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", adoptedRules, Now);

        var competition = Competition.Create(created);

        for (var i = 0; i < competitorCount; i++)
        {
            var registered = competition.RegisterCompetitor(CompetitorId.New(), PersonId.New(), Now);
            competition = competition.Apply(registered.Value);
        }

        return competition;
    }

    // ------------------------------------------------------- configuration

    [Fact]
    public void Back_to_backs_are_prevented_until_configured_otherwise()
    {
        var competition = CompetitionAdopting(SeedF5J.Definition, 12);

        competition.AllowBackToBacks.Should().BeFalse();
    }

    [Fact]
    public void ConfigureBackToBackPolicy_happy_path_folds_the_policy()
    {
        var competition = CompetitionAdopting(SeedF5J.Definition, 12);

        var result = competition.ConfigureBackToBackPolicy(allowBackToBacks: true, "CD", Now);

        result.IsSuccess.Should().BeTrue(result.Code ?? "configuration succeeded");
        result.Value.AllowBackToBacks.Should().BeTrue();

        var updated = competition.Apply(result.Value);
        updated.AllowBackToBacks.Should().BeTrue();
    }

    [Fact]
    public void ConfigureBackToBackPolicy_reconfiguration_is_allowed_and_replaces_last_wins()
    {
        var competition = CompetitionAdopting(SeedF5J.Definition, 12);

        var first = competition.ConfigureBackToBackPolicy(allowBackToBacks: true, "CD", Now);
        first.IsSuccess.Should().BeTrue();
        competition = competition.Apply(first.Value);

        var second = competition.ConfigureBackToBackPolicy(allowBackToBacks: false, "CD", Now);

        second.IsSuccess.Should().BeTrue(second.Code ?? "reconfiguration succeeded");
        var updated = competition.Apply(second.Value);
        updated.AllowBackToBacks.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ConfigureBackToBackPolicy_with_a_blank_by_fails_with_a_stable_code(string blankBy)
    {
        var competition = CompetitionAdopting(SeedF5J.Definition, 12);

        var result = competition.ConfigureBackToBackPolicy(allowBackToBacks: true, blankBy, Now);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("configureBackToBackPolicy.byBlank");
    }

    // ------------------------------------------------------------ warning

    [Fact]
    public void DrawPhase_with_avoidable_boundaries_warns_nothing()
    {
        var competition = CompetitionAdopting(SeedF5J.Definition, 12);

        var result = competition.DrawPhase(4, [], Now);

        result.IsSuccess.Should().BeTrue(result.Code ?? "generation succeeded");
        result.Value.Warnings.Should().BeEmpty();
        result.Advisories.Should().BeEmpty();
    }

    [Fact]
    public void DrawPhase_where_back_to_backs_survive_warns_one_entry_per_boundary()
    {
        // Five pilots against a SHOULD-level minimum of six: one whole-field
        // group per round, so every boundary overlaps fully and prevention is
        // geometrically impossible — the warn-through path, deterministically.
        var competition = CompetitionAdopting(SingleTaskShouldDefinition(), 5);

        var result = competition.DrawPhase(3, [], Now);

        result.IsSuccess.Should().BeTrue(result.Code ?? "generation succeeded");

        var backToBacks = result.Value.Warnings!
            .Where(w => w.Code == "drawPhase.backToBackUnavoidable")
            .ToArray();
        backToBacks.Length.Should().Be(2);
        backToBacks[0].Message.Should().Contain("Round 1 → Round 2");
        backToBacks[0].Message.Should().Contain("5 pilot(s)");
        backToBacks[1].Message.Should().Contain("Round 2 → Round 3");

        // The synchronous channel carries the same entries (beside the
        // SHOULD-minimum ones), and the fold retains them on the phase.
        result.Advisories.Should().Equal(result.Value.Warnings!);

        var folded = competition.Apply(result.Value);
        folded.Phases.Single().Warnings.Should().Equal(result.Value.Warnings!);
    }

    [Fact]
    public void DrawPhase_with_allowed_back_to_backs_never_warns_for_them()
    {
        var competition = CompetitionAdopting(SingleTaskShouldDefinition(), 5);
        var configured = competition.ConfigureBackToBackPolicy(allowBackToBacks: true, "CD", Now);
        configured.IsSuccess.Should().BeTrue();
        competition = competition.Apply(configured.Value);

        var result = competition.DrawPhase(3, [], Now);

        result.IsSuccess.Should().BeTrue(result.Code ?? "generation succeeded");
        result.Value.Warnings.Should().NotContain(w => w.Code == "drawPhase.backToBackUnavoidable");
        result.Advisories.Should().NotContain(w => w.Code == "drawPhase.backToBackUnavoidable");
    }
}
