using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Decide tests for <see cref="Entry.RecordPenalty"/>: each defect code, payload round-trip and fold,
/// plus the Entry half of the penalty append-only invariant P3.</summary>
public class RecordEntryPenaltyDecideTests
{
    private static readonly EntryId SampleId = EntryId.New();
    private static readonly CompetitionId SampleCompetition = CompetitionId.New();
    private static readonly GroupId SampleGroup = GroupId.New();
    private static readonly CompetitorId SampleCompetitor = CompetitorId.New();

    private static readonly ImmutableArray<PenaltyDefinition> SamplePenaltyDefinitions =
    [
        new() { InfractionType = "motorRestartInFlight", Effects = [new(PenaltyEffect.ZeroFlight)] },
        new() { InfractionType = "hitPersonOtherThanTimer", Effects = [new(PenaltyEffect.ZeroRound)] },
    ];

    // One definition restricting the scopes its records may carry.
    private static readonly ImmutableArray<PenaltyDefinition> FlightOnlyPermittedDefinitions =
    [
        new()
        {
            InfractionType = "motorRestartInFlight",
            Effects = [new(PenaltyEffect.ZeroFlight)],
            PermittedScopes = [PenaltyScope.Flight],
        },
    ];

    private static Entry SampleEntry() =>
        Entry.Create(new EntryOpened(
            SampleId, SampleCompetition, 1, 1, 1,
            SampleGroup, SampleCompetitor, ReflightRole.Original, DateTimeOffset.UtcNow))
            .Apply(new FlightOpened(1, DateTimeOffset.UtcNow)); // Open flight 1 for Flight-scoped penalties

    private static Penalty FlightPenalty() =>
        new() { InfractionType = "motorRestartInFlight", Scope = PenaltyScope.Flight, FlightSequence = 1 };

    // ------------------------------------------------------------------- FAILURES

    [Fact]
    public void RecordPenalty_against_an_annulled_entry_fails_with_a_stable_code()
    {
        var entry = SampleEntry().Apply(Entry.AnnulEntry("protest", "jury", DateTimeOffset.UtcNow).Value);

        var result = entry.RecordPenalty(FlightPenalty(), SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("entry.annulled");
    }

    [Fact]
    public void RecordPenalty_with_a_competition_scope_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { Scope = PenaltyScope.Competition };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.wrongScope");
    }

    [Fact]
    public void RecordPenalty_with_a_competitor_ref_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { CompetitorRef = CompetitorId.New() };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.subjectNotAllowed");
    }

    [Fact]
    public void RecordPenalty_with_a_task_round_coordinate_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { TaskRound = new TaskRoundCoordinate(0, 1, 1) };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.subjectNotAllowed");
    }

    [Fact]
    public void RecordPenalty_with_an_undeclared_infraction_type_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { InfractionType = "madeUp" };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.infractionTypeNotDeclared");
    }

    [Fact]
    public void RecordPenalty_with_a_blank_by_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { By = "   " };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.byBlank");
    }

    // -------------------------------------------------------------------- SUCCESS

    [Fact]
    public void RecordPenalty_succeeds_round_tripping_the_payload_into_the_event()
    {
        const string by = "the scorer";
        var penalty = FlightPenalty() with { By = by };

        var result = SampleEntry().RecordPenalty(penalty, SamplePenaltyDefinitions);

        result.IsSuccess.Should().BeTrue();
        result.Value.Penalty.Should().Be(penalty);
        result.Value.Penalty.By.Should().Be(by);
    }

    [Fact]
    public void An_absent_by_is_accepted()
    {
        var result = SampleEntry().RecordPenalty(FlightPenalty(), SamplePenaltyDefinitions);

        result.IsSuccess.Should().BeTrue();
        result.Value.Penalty.By.Should().BeNull();
    }

    [Fact]
    public void Folding_a_recorded_penalty_grows_the_penalties_list()
    {
        var entry = SampleEntry();
        var decision = entry.RecordPenalty(FlightPenalty(), SamplePenaltyDefinitions);

        var folded = entry.Apply(decision.Value);

        folded.Penalties.Should().ContainSingle();
        folded.Penalties[0].Should().Be(FlightPenalty());
    }

    // Scope gate: outside PermittedScopes is refused (scopeNotAllowed); annulled, wrongScope and
    // subjectNotAllowed are checked first.

    [Fact]
    public void RecordPenalty_at_a_permitted_scope_succeeds()
    {
        var result = SampleEntry().RecordPenalty(FlightPenalty(), FlightOnlyPermittedDefinitions);

        result.IsSuccess.Should().BeTrue();
        result.Value.Penalty.Scope.Should().Be(PenaltyScope.Flight);
    }

    [Fact]
    public void RecordPenalty_outside_the_permitted_scopes_fails_with_a_stable_code()
    {
        var penalty = FlightPenalty() with { Scope = PenaltyScope.Entry, FlightSequence = null };

        var result = SampleEntry().RecordPenalty(penalty, FlightOnlyPermittedDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.scopeNotAllowed");
    }

    [Fact]
    public void A_competition_scoped_record_against_an_entry_still_reports_wrong_scope()
    {
        var penalty = FlightPenalty() with { Scope = PenaltyScope.Competition };

        var result = SampleEntry().RecordPenalty(penalty, FlightOnlyPermittedDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.wrongScope");
    }

    // P-ScopeGate (Entry half): succeeds iff PermittedScopes is null or contains the scope.
    // FlightSequence is well-formed for its scope, so the scope gate decides.
    [Fact]
    public void P_ScopeGate_success_iff_permitted_scopes_is_null_or_contains_the_recorded_scope()
    {
        ImmutableArray<PenaltyScope>?[] permittedScopes =
        [
            null,
            [PenaltyScope.Flight],
            [PenaltyScope.Entry],
            [PenaltyScope.Flight, PenaltyScope.Entry],
        ];
        var gen =
            from scope in Gen.OneOf(PenaltyScope.Flight, PenaltyScope.Entry)
            from permitted in Gen.OneOf(permittedScopes)
            select (scope, permitted);

        gen.Sample(tuple =>
        {
            var (scope, permitted) = tuple;
            var definitions = ImmutableArray.Create(
                new PenaltyDefinition
                {
                    InfractionType = "motorRestartInFlight",
                    Effects = [new(PenaltyEffect.ZeroFlight)],
                    PermittedScopes = permitted,
                });

            // A Flight-scoped record names its attempt (SampleEntry has flight 1
            // opened); an Entry-scoped record carries none.
            var penalty = new Penalty
            {
                InfractionType = "motorRestartInFlight",
                Scope = scope,
                FlightSequence = scope == PenaltyScope.Flight ? 1 : null,
            };
            var result = SampleEntry().RecordPenalty(penalty, definitions);

            var shouldSucceed = permitted is null || permitted.Value.Contains(scope);
            result.IsSuccess.Should().Be(shouldSucceed);
            if (!shouldSucceed)
            {
                result.Code.Should().Be("recordPenalty.scopeNotAllowed");
            }
        });
    }

    // ==================================== FlightSequence validation
    // A Flight-scoped penalty needs a valid FlightSequence naming an opened flight; Entry-scoped refuses one.

    [Fact]
    public void A_flight_scoped_penalty_without_a_flight_sequence_is_refused()
    {
        var result = SampleEntry().RecordPenalty(
            FlightPenalty() with { FlightSequence = null }, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.flightSequenceRequired");
    }

    [Fact]
    public void A_flight_scoped_penalty_with_a_non_positive_flight_sequence_is_refused()
    {
        var result = SampleEntry().RecordPenalty(
            FlightPenalty() with { FlightSequence = 0 }, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.flightSequenceRequired");
    }

    [Fact]
    public void A_flight_scoped_penalty_on_an_unopened_flight_sequence_is_refused()
    {
        // SampleEntry has only flight 1 opened; sequence 2 has not happened yet.
        var result = SampleEntry().RecordPenalty(
            FlightPenalty() with { FlightSequence = 2 }, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.flightNotOpened");
    }

    [Fact]
    public void An_entry_scoped_penalty_carrying_a_flight_sequence_is_refused()
    {
        var result = SampleEntry().RecordPenalty(
            FlightPenalty() with { Scope = PenaltyScope.Entry }, SamplePenaltyDefinitions);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("recordPenalty.flightSequenceForbidden");
    }

    // ======================================================================= PROPERTY TESTS — P3
    // Penalties are append-only: n successful records fold to n penalties, every payload in order.

    private static readonly Gen<Penalty> EntryPenaltyGen =
        from byValue in Gen.OneOf(null, "the scorer", "the CD")
        select new Penalty
        {
            InfractionType = "motorRestartInFlight",
            Scope = PenaltyScope.Flight,
            FlightSequence = 1, // SampleEntry has flight 1 opened
            By = byValue,
        };

    [Fact]
    public void Penalties_are_append_only()
    {
        EntryPenaltyGen.Array[1, 5].Sample(penalties =>
        {
            var entry = SampleEntry();

            foreach (var penalty in penalties)
            {
                var decision = entry.RecordPenalty(penalty, SamplePenaltyDefinitions);
                decision.IsSuccess.Should().BeTrue();
                entry = entry.Apply(decision.Value);
            }

            entry.Penalties.Length.Should().Be(penalties.Length);
            entry.Penalties.Should().Equal(penalties);
        });
    }
}
