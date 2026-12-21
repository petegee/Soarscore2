// The one-line summary of each event kind: every optional clause appears exactly when its fact is present,
// and every either/or wording follows the fact it reports.

using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using CompetitionPenaltyRecorded = Soarscore.Domain.Competitions.PenaltyRecorded;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class EventLogSummariserTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 11, 9, 0, 0, TimeSpan.Zero);
    private static readonly CompetitorId Pilot = CompetitorId.New();
    private static readonly EventLogNames Names = new(new Dictionary<CompetitorId, string> { [Pilot] = "Steve Warner (#102)" });

    private static string? Line(IDomainEvent @event) => EventLogSummariser.Summarise(@event, Names);

    private static PhaseDrawn Drawn(string? prescribedBy, IReadOnlyList<Advisory>? warnings) => new(
        0, PhaseType.Preliminary, new Draw { CreatedAt = Now, Status = "drawn" },
        [new Round { Ordinal = 1, TaskRounds = [] }, new Round { Ordinal = 2, TaskRounds = [] }],
        Now, prescribedBy, warnings);

    [Fact]
    public void A_drawn_phase_names_who_prescribed_it_and_how_many_warnings_only_when_there_are_some()
    {
        Line(Drawn(null, null)).Should().Be("Phase 0 drawn: 2 round(s)");
        Line(Drawn(null, [])).Should().Be("Phase 0 drawn: 2 round(s)");
        Line(Drawn("CD", [new Advisory("backToBack", "x")])).Should().Be("Phase 0 drawn: 2 round(s), prescribed by CD, 1 warning(s) recorded");
    }

    [Fact]
    public void A_parameter_binding_names_its_round_scope_only_when_it_has_one()
    {
        var binding = new ParameterBinding { ParameterName = "cap", BoundValue = MeasuredValue.Of(120m), By = "CD", At = Now };

        Line(new ParameterBound(binding)).Should().Be("Parameter \"cap\" bound to 120 by CD");
        Line(new ParameterBound(binding with { PhaseOrdinal = 0, RoundOrdinal = 2 }))
            .Should().Be("Parameter \"cap\" bound to 120 by CD (phase 0, round 2)");
    }

    [Fact]
    public void An_amended_rule_set_is_reported_as_amended_retroactively()
    {
        var amendment = new RulesAmendment { Definition = ClassDefinitionFixtures.Minimal(), Reason = "typo", By = "CD", At = Now };

        Line(new RulesAmended(amendment)).Should().Be("Rules amended retroactively");
    }

    [Fact]
    public void A_scoring_team_membership_says_when_the_member_does_not_contribute()
    {
        var team = new ScoringTeamId(Guid.NewGuid());
        ScoringTeamMembershipAssigned Assigned(bool contributes) => new(
            new ScoringTeamMembership { CompetitorRef = Pilot, TeamRef = team, Contributes = contributes }, Now);

        Line(Assigned(true)).Should().Be($"Steve Warner (#102) assigned to scoring team {team.Value}");
        Line(Assigned(false)).Should().Be($"Steve Warner (#102) assigned to scoring team {team.Value} (non-contributing)");
    }

    [Fact]
    public void Team_classification_and_back_to_back_settings_report_which_way_they_were_set()
    {
        static TeamClassificationConfigured Classification(bool enabled) => new(
            new TeamClassificationConfiguration { Enabled = enabled, Method = "bestThreeScoreSum" }, Now);

        Line(Classification(true)).Should().Be("Team classification enabled (method: bestThreeScoreSum)");
        Line(Classification(false)).Should().Be("Team classification disabled (method: bestThreeScoreSum)");
        Line(new BackToBackPolicyConfigured(true, Now)).Should().Be("Back-to-back flying allowed");
        Line(new BackToBackPolicyConfigured(false, Now)).Should().Be("Back-to-back flying prevented");
    }

    [Fact]
    public void A_competition_penalty_names_the_penalised_competitor_only_when_it_has_one_and_sizes_a_discretionary_one()
    {
        var declared = new Penalty { InfractionType = "safetyZone", Scope = PenaltyScope.Competition };
        var deduct = new Penalty
        {
            Scope = PenaltyScope.Competition,
            CompetitorRef = Pilot,
            Discretionary = new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 12.50m),
            Reason = "unsafe launch",
        };
        var zero = deduct with { Discretionary = new PenaltyEffectSpec(PenaltyEffect.ZeroFlight) };

        Line(new CompetitionPenaltyRecorded(declared)).Should().Be("Penalty recorded (Competition): safetyZone");
        Line(new CompetitionPenaltyRecorded(deduct))
            .Should().Be("Penalty recorded (Competition) against Steve Warner (#102): discretionary DeductPoints 12.5 — unsafe launch");
        Line(new CompetitionPenaltyRecorded(zero))
            .Should().Be("Penalty recorded (Competition) against Steve Warner (#102): discretionary ZeroFlight — unsafe launch");
    }

    [Fact]
    public void A_captured_measurement_names_its_instrument_only_when_it_has_one_and_reads_each_kind_of_value()
    {
        static MeasurementCaptured Captured(MeasuredValue value, string? instrument = null) => new(
            2, new Measurement { Metric = "height", Value = value, Instrument = instrument, CapturedAt = Now });

        Line(Captured(MeasuredValue.Of(120m))).Should().Be("Flight 2: height = 120");
        Line(Captured(MeasuredValue.Of(120m), "tape-a")).Should().Be("Flight 2: height = 120 (on tape-a)");
        Line(Captured(MeasuredValue.Of(true))).Should().Be("Flight 2: height = True");
        Line(Captured(new MeasuredValue { Kind = MeasuredKind.Number })).Should().Be("Flight 2: height = ?");
        Line(Captured(new MeasuredValue { Kind = MeasuredKind.Flag })).Should().Be("Flight 2: height = ?");
        Line(Captured(new MeasuredValue { Kind = (MeasuredKind)9 })).Should().Be("Flight 2: height = ?");
    }

    [Fact]
    public void Person_changes_report_what_changed_without_the_values()
    {
        Line(new ContactDetailsChanged(new ContactDetails { Email = "a@b.c" }, Now)).Should().Be("Contact details changed");
        Line(new ClubAffiliationChanged(null, Now)).Should().Be("Club affiliation cleared");
        Line(new ClubAffiliationChanged(new ClubAffiliation { ClubName = "Soar Club" }, Now)).Should().Be("Club affiliation changed");
    }
}
