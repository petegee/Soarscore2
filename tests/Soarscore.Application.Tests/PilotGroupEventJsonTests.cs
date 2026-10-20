// kanban/completed/pilot-groups.md WI-6. Round-trips for all five
// pilot-group events through SoarscoreEventJson: the $kind discriminators
// (registry tag == discriminator, SoarscoreEventTypes.cs's discipline), the
// Members list and Owner serialising as nested {"value":"…"} PersonIds —
// assert the shape, consistent with CompetitorRegistered's precedent (no
// flattening converter, a log-wide decision if ever).

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests;

public class PilotGroupEventJsonTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void All_five_events_round_trip_through_SoarscoreEventJson_byte_for_byte()
    {
        PilotGroupEvent[] events =
        [
            new PilotGroupCreated(PilotGroupId.New(), PersonId.New(), "NZ Pilots", [PersonId.New(), PersonId.New()], Now),
            new PilotGroupRenamed("Canterbury", Now),
            new PilotGroupMemberAdded(PersonId.New(), Now),
            new PilotGroupMemberRemoved(PersonId.New(), Now),
            new PilotGroupDeleted(Now),
        ];

        foreach (var @event in events)
        {
            var json = JsonSerializer.Serialize(@event, SoarscoreEventJson.Options);
            var reread = JsonSerializer.Deserialize<PilotGroupEvent>(json, SoarscoreEventJson.Options);
            var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

            reemitted.Should().Be(json);
        }
    }

    [Theory]
    [InlineData(typeof(PilotGroupCreated), "pilotGroupCreated")]
    [InlineData(typeof(PilotGroupRenamed), "pilotGroupRenamed")]
    [InlineData(typeof(PilotGroupMemberAdded), "pilotGroupMemberAdded")]
    [InlineData(typeof(PilotGroupMemberRemoved), "pilotGroupMemberRemoved")]
    [InlineData(typeof(PilotGroupDeleted), "pilotGroupDeleted")]
    public void Each_event_carries_its_kind_discriminator(Type eventType, string kind)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        PilotGroupEvent @event = eventType.Name switch
        {
            nameof(PilotGroupCreated) => new PilotGroupCreated(PilotGroupId.New(), PersonId.New(), "NZ Pilots", [], Now),
            nameof(PilotGroupRenamed) => new PilotGroupRenamed("Canterbury", Now),
            nameof(PilotGroupMemberAdded) => new PilotGroupMemberAdded(PersonId.New(), Now),
            nameof(PilotGroupMemberRemoved) => new PilotGroupMemberRemoved(PersonId.New(), Now),
            _ => new PilotGroupDeleted(Now),
        };

        var json = JsonSerializer.Serialize(@event, SoarscoreEventJson.Options);

        json.Should().Contain($"\"$kind\":\"{kind}\"");
    }

    [Fact]
    public void Created_event_serialises_owner_and_members_as_nested_PersonIds()
    {
        var owner = PersonId.New();
        var alice = PersonId.New();
        var bob = PersonId.New();
        PilotGroupEvent created = new PilotGroupCreated(PilotGroupId.New(), owner, "NZ Pilots", [alice, bob], Now);

        var json = JsonSerializer.Serialize(created, SoarscoreEventJson.Options);

        json.Should().Contain($"\"owner\":{{\"value\":\"{owner.Value}\"}}");
        json.Should().Contain($"\"members\":[{{\"value\":\"{alice.Value}\"}},{{\"value\":\"{bob.Value}\"}}]");

        var reread = JsonSerializer.Deserialize<PilotGroupEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);
        reemitted.Should().Be(json);
    }
}
