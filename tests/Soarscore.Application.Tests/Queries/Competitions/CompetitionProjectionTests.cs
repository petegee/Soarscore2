// An out-of-scope event type against a non-null summary is a no-op rather than a throw: Apply's default arm is `_ => current`,
// unlike the People and ClassDefinition projections' `_ => throw`, because those event types have no producing command yet.

using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class CompetitionProjectionTests
{
    private static readonly ClassDefinition SampleDefinition = Corpus.All[0].Definition;

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = SampleDefinition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SampleDefinition.Version,
            AdoptedAt = DateTimeOffset.UtcNow,
        };

    private static CompetitionCreated SampleCreatedEvent() =>
        new(
            CompetitionId.New(),
            "Club Champs 2026",
            "Auckland",
            new DateOnly(2026, 3, 14),
            new DateOnly(2026, 3, 15),
            "1.0.0",
            SampleAdoptedRules(),
            DateTimeOffset.UtcNow);

    [Fact]
    public void CompetitionCreated_builds_the_expected_summary()
    {
        var @event = SampleCreatedEvent();

        var summary = CompetitionProjection.Apply(null, @event);

        summary.Should().NotBeNull();
        summary.Id.Should().Be(@event.Id);
        summary.Name.Should().Be(@event.Name);
        summary.Location.Should().Be(@event.Location);
        summary.StartDate.Should().Be(@event.StartDate);
        summary.EndDate.Should().Be(@event.EndDate);
        summary.ClassName.Should().Be(SampleDefinition.Name);
        summary.ClassContentHash.Should().Be(@event.AdoptedRules.SourceClassId);
        summary.OrganiserRef.Should().BeNull();
    }

    [Fact]
    public void CompetitionCreated_carries_the_organiser_onto_the_summary()
    {
        var organiser = PersonId.New();
        var @event = SampleCreatedEvent() with { OrganiserRef = organiser };

        var summary = CompetitionProjection.Apply(null, @event);

        summary!.OrganiserRef.Should().Be(organiser);
    }

    [Fact]
    public void An_out_of_scope_event_type_against_a_non_null_summary_is_a_no_op()
    {
        var summary = CompetitionProjection.Apply(null, SampleCreatedEvent())!;
        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = DateTimeOffset.UtcNow,
        };

        var result = CompetitionProjection.Apply(summary, new CompetitorRegistered(competitor, DateTimeOffset.UtcNow));

        result.Should().BeSameAs(summary);
    }

    [Fact]
    public void An_out_of_scope_event_type_against_a_null_summary_is_also_a_no_op_rather_than_a_throw()
    {
        var result = CompetitionProjection.Apply(null, new TaskRoundCompleted(1, 1, 1, DateTimeOffset.UtcNow));

        result.Should().BeNull();
    }

    // ---- Capture policy on the summary: FindCapturePolicyAsync reads this, never a stream fold.

    [Fact]
    public void A_fresh_summary_has_no_configured_policy_and_CapturePolicyConfigured_sets_it()
    {
        var summary = CompetitionProjection.Apply(null, SampleCreatedEvent())!;
        summary.CapturePolicy.Should().BeNull();

        var policy = new CapturePolicy(CapturePolicyMode.AllowList, [PersonId.New()]);

        var updated = CompetitionProjection.Apply(summary, new CapturePolicyConfigured(policy, DateTimeOffset.UtcNow));

        updated!.CapturePolicy.Should().BeSameAs(policy);
        updated.State.Should().Be(summary.State);
        updated.Id.Should().Be(summary.Id);
    }

    [Fact]
    public void CapturePolicyConfigured_is_last_wins_on_replay()
    {
        // Reconfiguration is allowed any time, including mid-contest: the fold replaces the policy whole.
        var summary = CompetitionProjection.Apply(null, SampleCreatedEvent())!;
        var first = new CapturePolicy(CapturePolicyMode.OrganisersOnly, []);
        var second = new CapturePolicy(CapturePolicyMode.CompetitorsOnly, []);

        var afterFirst = CompetitionProjection.Apply(summary, new CapturePolicyConfigured(first, DateTimeOffset.UtcNow))!;
        var afterSecond = CompetitionProjection.Apply(afterFirst, new CapturePolicyConfigured(second, DateTimeOffset.UtcNow))!;

        afterSecond.CapturePolicy.Should().BeSameAs(second);
    }

    [Fact]
    public void CapturePolicyConfigured_against_a_null_summary_is_a_no_op_rather_than_a_throw()
    {
        var result = CompetitionProjection.Apply(
            null, new CapturePolicyConfigured(new CapturePolicy(CapturePolicyMode.OrganisersOnly, []), DateTimeOffset.UtcNow));

        result.Should().BeNull();
    }

    // ---- State: the summary mirrors the live phase's draw and the competition's finalisation.

    private static Finalised FinalisedAt(FinalisationScope scope) => new(new Finalisation
    {
        Scope = scope,
        Revision = 1,
        By = "CD",
        At = DateTimeOffset.UtcNow,
        DeclaredResults = [],
    });

    [Fact]
    public void A_new_summary_is_created_and_follows_the_draw_through_drawn_accepted_rejected_and_finalised()
    {
        var created = CompetitionProjection.Apply(null, SampleCreatedEvent())!;
        var drawn = CompetitionProjection.Apply(
            created, new PhaseDrawn(0, PhaseType.Preliminary, new Draw { CreatedAt = DateTimeOffset.UtcNow, Status = "drawn" }, [], DateTimeOffset.UtcNow))!;
        var accepted = CompetitionProjection.Apply(drawn, new DrawAccepted(0, DateTimeOffset.UtcNow))!;
        var rejected = CompetitionProjection.Apply(accepted, new DrawRejected(0, "too many repeats", DateTimeOffset.UtcNow))!;
        var finalised = CompetitionProjection.Apply(accepted, FinalisedAt(FinalisationScope.Competition))!;

        created.State.Should().Be("created");
        drawn.State.Should().Be("drawn");
        accepted.State.Should().Be("accepted");
        rejected.State.Should().Be("created");
        finalised.State.Should().Be("finalised");
    }

    [Fact]
    public void A_phase_scope_finalisation_leaves_the_competition_state_alone()
    {
        var accepted = CompetitionProjection.Apply(
            CompetitionProjection.Apply(null, SampleCreatedEvent()),
            new DrawAccepted(0, DateTimeOffset.UtcNow))!;

        CompetitionProjection.Apply(accepted, FinalisedAt(FinalisationScope.Phase)).Should().BeSameAs(accepted);
    }

    [Fact]
    public void Draw_and_finalisation_events_against_no_summary_leave_none()
    {
        var at = DateTimeOffset.UtcNow;
        var draw = new Draw { CreatedAt = at, Status = "drawn" };

        CompetitionProjection.Apply(null, new PhaseDrawn(0, PhaseType.Preliminary, draw, [], at)).Should().BeNull();
        CompetitionProjection.Apply(null, new DrawAccepted(0, at)).Should().BeNull();
        CompetitionProjection.Apply(null, new DrawRejected(0, "no", at)).Should().BeNull();
        CompetitionProjection.Apply(null, FinalisedAt(FinalisationScope.Competition)).Should().BeNull();
    }
}
