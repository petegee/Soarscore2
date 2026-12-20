using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Refusals that carry detail an organiser reads (the permitted scopes, the missing reading),
/// and the ids that bind from query text.</summary>
public class EntryRefusalDetailTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Sample = new(0x0f8fad5b, 0xd9cb, 0x469f, 0xa1, 0x65, 0x70, 0x86, 0x77, 0x28, 0x95, 0x0e);

    private static Entry EntryWithFlight() =>
        Entry.Create(new EntryOpened(
            EntryId.New(), CompetitionId.New(), 0, 1, 1,
            GroupId.New(), CompetitorId.New(), ReflightRole.Original, Now))
            .Apply(new FlightOpened(1, Now));

    [Fact]
    public void A_penalty_outside_its_permitted_scopes_lists_every_permitted_scope()
    {
        PenaltyDefinition[] definitions =
        [
            new()
            {
                InfractionType = "late",
                Effects = [new(PenaltyEffect.ZeroFlight)],
                PermittedScopes = [PenaltyScope.Competition, PenaltyScope.TaskRound],
            },
        ];
        var penalty = new Penalty { InfractionType = "late", Scope = PenaltyScope.Entry };

        var refused = EntryWithFlight().RecordPenalty(penalty, [.. definitions]);

        refused.Code.Should().Be("recordPenalty.scopeNotAllowed");
        refused.Message.Should().Be("'late' declares permitted scopes [Competition, TaskRound]; Entry is not one of them.");
    }

    [Fact]
    public void A_capture_on_an_instrument_with_no_number_reports_no_reading()
    {
        ImmutableArray<MetricDefinition> metrics = [new() { Name = "landingDistance", Kind = MeasuredKind.Number, Unit = "m" }];
        ImmutableArray<DeclaredInstrument> declared =
        [
            new()
            {
                Instrument = "tape",
                Metric = "landingDistance",
                Scale = new ReadingScale { Unit = "m", Marks = [new ScaleMark(5m, 1m)], OffScaleReading = 0m },
            },
        ];
        var noNumber = new MeasuredValue { Kind = MeasuredKind.Number };

        var refused = EntryWithFlight().CaptureMeasurement(1, "landingDistance", noNumber, Now, metrics, "tape", declared);

        refused.Code.Should().Be("captureMeasurement.readingNotOnScale");
        refused.Message.Should().StartWith("'no reading' is not a mark on instrument 'tape'");
    }

    [Fact]
    public void Entry_person_and_pilot_group_ids_parse_from_a_guid_and_refuse_anything_else()
    {
        EntryId.TryParse(Sample.ToString(), null, out var entry).Should().BeTrue();
        PersonId.TryParse(Sample.ToString(), null, out var person).Should().BeTrue();
        PilotGroupId.TryParse(Sample.ToString(), null, out var pilotGroup).Should().BeTrue();

        entry.Should().Be(new EntryId(Sample));
        person.Should().Be(new PersonId(Sample));
        pilotGroup.Should().Be(new PilotGroupId(Sample));
        entry.ToString().Should().Be(Sample.ToString());
        person.ToString().Should().Be(Sample.ToString());
        pilotGroup.ToString().Should().Be(Sample.ToString());

        EntryId.TryParse("not-a-guid", null, out var badEntry).Should().BeFalse();
        PersonId.TryParse(null, null, out var badPerson).Should().BeFalse();
        PilotGroupId.TryParse("", null, out var badGroup).Should().BeFalse();
        badEntry.Value.Should().BeEmpty();
        badPerson.Value.Should().BeEmpty();
        badGroup.Value.Should().BeEmpty();
    }
}
