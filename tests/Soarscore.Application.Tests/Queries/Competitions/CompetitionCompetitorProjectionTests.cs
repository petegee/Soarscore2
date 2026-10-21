// kanban/completed/ss_capture-policy-modes.md WI-1's own "Verify": feed
// CompetitorRegistered / CompetitorWithdrawn through
// CompetitionCompetitorProjection.Apply and check the minted/updated row,
// then feed an out-of-scope event type and assert pass-through rather than a
// throw — CompetitionProjection.cs's tolerance, which these rows share
// because a real competition stream carries dozens of event types they do
// not fold.

using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class CompetitionCompetitorProjectionTests
{
    private static readonly CompetitionId SampleCompetition = CompetitionId.New();
    private static readonly DateTimeOffset At = new(2026, 10, 7, 0, 0, 0, TimeSpan.Zero);

    private static Competitor SampleCompetitor(PersonId person) =>
        new()
        {
            Id = CompetitorId.New(),
            PersonRef = person,
            CompetitorNumber = 1,
            RegisteredAt = At,
        };

    [Fact]
    public void CompetitorRegistered_with_no_current_row_mints_the_row()
    {
        var person = PersonId.New();
        var competitor = SampleCompetitor(person);

        var row = CompetitionCompetitorProjection.Apply(null, new CompetitorRegistered(competitor, At), SampleCompetition);

        row.Should().NotBeNull();
        row!.Id.Should().Be(competitor.Id);
        row.CompetitionRef.Should().Be(SampleCompetition);
        row.PersonRef.Should().Be(person);
        row.WithdrawnAt.Should().BeNull();
    }

    [Fact]
    public void CompetitorRegistered_against_an_existing_row_keeps_it_including_a_recorded_withdrawal()
    {
        var competitor = SampleCompetitor(PersonId.New());
        var withdrawn = new CompetitionCompetitorRow(competitor.Id, SampleCompetition, competitor.PersonRef, At);

        var result = CompetitionCompetitorProjection.Apply(
            withdrawn, new CompetitorRegistered(competitor, At.AddMinutes(1)), SampleCompetition);

        result.Should().BeSameAs(withdrawn);
    }

    [Fact]
    public void CompetitorWithdrawn_records_withdrawnAt_on_the_matching_row()
    {
        var competitor = SampleCompetitor(PersonId.New());
        var row = CompetitionCompetitorProjection.Apply(null, new CompetitorRegistered(competitor, At), SampleCompetition)!;
        var withdrawnAt = At.AddHours(2);

        var result = CompetitionCompetitorProjection.Apply(row, new CompetitorWithdrawn(competitor.Id, withdrawnAt), SampleCompetition);

        result.Should().NotBeNull();
        result!.Id.Should().Be(competitor.Id);
        result.CompetitionRef.Should().Be(SampleCompetition);
        result.PersonRef.Should().Be(competitor.PersonRef);
        result.WithdrawnAt.Should().Be(withdrawnAt);
    }

    [Fact]
    public void CompetitorWithdrawn_for_another_competitor_leaves_the_row_untouched()
    {
        var competitor = SampleCompetitor(PersonId.New());
        var row = CompetitionCompetitorProjection.Apply(null, new CompetitorRegistered(competitor, At), SampleCompetition)!;

        var result = CompetitionCompetitorProjection.Apply(row, new CompetitorWithdrawn(CompetitorId.New(), At), SampleCompetition);

        result.Should().BeSameAs(row);
    }

    [Fact]
    public void CompetitorWithdrawn_with_no_current_row_is_tolerated_as_null_rather_than_a_throw()
    {
        var result = CompetitionCompetitorProjection.Apply(null, new CompetitorWithdrawn(CompetitorId.New(), At), SampleCompetition);

        result.Should().BeNull();
    }

    [Fact]
    public void An_out_of_scope_event_type_is_a_pass_through()
    {
        var competitor = SampleCompetitor(PersonId.New());
        var row = CompetitionCompetitorProjection.Apply(null, new CompetitorRegistered(competitor, At), SampleCompetition)!;
        var policyEvent = new CapturePolicyConfigured(new CapturePolicy(CapturePolicyMode.AllowList, []), At);

        CompetitionCompetitorProjection.Apply(row, policyEvent, SampleCompetition).Should().BeSameAs(row);
        CompetitionCompetitorProjection.Apply(null, policyEvent, SampleCompetition).Should().BeNull();
    }
}
