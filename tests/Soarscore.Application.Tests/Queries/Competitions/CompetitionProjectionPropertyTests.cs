// CompetitionProjection passes through every event type it does not read. Finalised is here at
// phase scope only: freezing a phase is not the competition being over.

using CsCheck;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class CompetitionProjectionPropertyTests
{
    // One minimal instance per non-CompetitionCreated event type, sampled by Gen.OneOf.
    private static readonly CompetitionEvent[] OtherEventTypes = BuildOtherEventTypes();

    private static readonly Gen<CompetitionEvent> AnyOtherEvent = Gen.OneOf(OtherEventTypes);

    private static readonly Gen<CompetitionSummary> AnySummary =
        from id in Gen.Guid
        from name in Gen.String[1, 40]
        from location in Gen.String[1, 40]
        from startOffset in Gen.Int[0, 3650]
        from endOffset in Gen.Int[0, 3650]
        from className in Gen.String[1, 40]
        from classContentHash in Gen.String[1, 64]
        from state in Gen.OneOf("created", "drawn", "finalised")
        select new CompetitionSummary(
            new CompetitionId(id),
            name,
            location,
            new DateOnly(2020, 1, 1).AddDays(startOffset),
            new DateOnly(2020, 1, 1).AddDays(endOffset),
            className,
            classContentHash,
            state,
            null,
            null);

    [Fact]
    public void Any_out_of_scope_event_type_against_any_summary_leaves_it_unchanged()
    {
        (from summary in AnySummary from @event in AnyOtherEvent select (summary, @event))
        .Sample(t => CompetitionProjection.Apply(t.summary, t.@event) == t.summary);
    }

    private static CompetitionEvent[] BuildOtherEventTypes()
    {
        var at = DateTimeOffset.UtcNow;
        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = at,
        };
        var group = new Group { Id = GroupId.New(), Ordinal = 1, CompetitorRefs = [CompetitorId.New()] };
        var penalty = new Penalty { InfractionType = "late launch", Scope = PenaltyScope.TaskRound };
        var rulesAmendment = new RulesAmendment
        {
            Definition = SeedData.Corpus.All[0].Definition,
            Reason = "corrected landing table",
            By = "CD",
            At = at,
        };
        var parameterBinding = new ParameterBinding
        {
            ParameterName = "workingTime",
            BoundValue = MeasuredValue.Of(600m),
            By = "CD",
            At = at,
        };
        var finalisation = new Finalisation
        {
            Scope = FinalisationScope.Phase,
            Revision = 1,
            By = "CD",
            At = at,
            DeclaredResults =
            [
                new DeclaredResult
                {
                    CompetitorRef = competitor.Id,
                    Aggregate = 987.5m,
                    Placing = 1,
                    Promoted = true,
                },
            ],
        };

        return
        [
            new CompetitorRegistered(competitor, at),
            new CompetitorWithdrawn(competitor.Id, at),
            new ReflightGroupAppended(1, 1, 1, group, "Mid-air collision", at),
            new TaskRoundCompleted(1, 1, 1, at),
            new TaskRoundAnnulled(1, 1, 1, "wind out of limits", at),
            new TaskRoundReopened(1, 1, 1, "a late score arrived", at),
            new RulesAmended(rulesAmendment),
            new ParameterBound(parameterBinding),
            new Finalised(finalisation),
            new PenaltyRecorded(penalty),
        ];
    }
}
