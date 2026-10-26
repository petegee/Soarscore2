// kanban/completed/ui_task-round-entries-read.md — finish-story review: an
// entry_index row whose stream is empty is the same index/stream defect as a
// missing Competition, so it fails as taskRoundEntries.inconsistent, never
// entry.notFound (a 404 on a filter route that otherwise answers 200 [] or a
// data-defect 500).

using AwesomeAssertions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Entries;

public class GetTaskRoundEntriesStreamDefectTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task An_index_row_with_no_stream_fails_as_inconsistent_naming_the_entry()
    {
        var store = new FakeEventStore();
        var query = new FakeEntryQuery();
        var competitionId = CompetitionId.New();
        var orphan = EntryId.New();

        // A Competition stream exists, so the failure is the Entry's own, not D5's missing-Competition case.
        (await store.AppendAsync(
            competitionId.Value,
            ExpectedVersion.NoStream,
            TestActor.Value,
            [new CompetitionCreated(competitionId, "Orphan", "Nowhere", new DateOnly(2026, 10, 27), new DateOnly(2026, 10, 28), "1.0.0", new AdoptedRules
                {
                    Definition = SeedF5J.Definition,
                    SourceClassId = "content-hash-orphan",
                    SourceVersion = SeedF5J.Definition.Version,
                    AdoptedAt = Now,
                }, Now)],
            TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
        query.Seed(new EntrySummary(orphan, competitionId, 0, 1, 1, GroupId.New(), CompetitorId.New(), ReflightRole.Original));

        var result = await new GetTaskRoundEntriesHandler(store, query).HandleAsync(
            new GetTaskRoundEntries(competitionId, 0, 1, 1, null),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be(GetTaskRoundEntriesHandler.InconsistentCode);
        result.Defects.Should().Contain(d => d.Message.Contains(orphan.ToString(), StringComparison.OrdinalIgnoreCase));
    }
}
