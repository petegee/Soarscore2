using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class DummyEventLogSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 11, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_entry_opened_for_a_dummy_names_the_pilot_and_the_dummy_and_a_plain_entry_does_not()
    {
        var pilot = CompetitorId.New();
        var names = new EventLogNames(new Dictionary<CompetitorId, string> { [pilot] = "Steve Warner (#102)" });
        EntryOpened Opened(string? label) =>
            new(EntryId.New(), CompetitionId.New(), 0, 3, 2, GroupId.New(), pilot, ReflightRole.Original, Now, DummyLabel: label);

        EventLogSummariser.Summarise(Opened("Dummy A"), names)
            .Should().Be("Steve Warner (#102) entered task-round 0.3.2 as Dummy A");
        EventLogSummariser.Summarise(Opened(null), names)
            .Should().Be("Steve Warner (#102) entered task-round 0.3.2");
    }
}
