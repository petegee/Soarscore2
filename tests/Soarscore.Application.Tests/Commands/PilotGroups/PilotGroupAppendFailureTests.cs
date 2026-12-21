// A refused append reaches the caller as the store's own failure code, never as a success.

using AwesomeAssertions;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common;
using Soarscore.Application.Tests.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Xunit;

namespace Soarscore.Application.Tests.Commands.PilotGroups;

public class PilotGroupAppendFailureTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 17, 9, 0, 0, TimeSpan.Zero);

    private sealed record Setup(
        AppendFailingEventStore Store, FakeCurrentUser User, PilotGroupId Group, PersonId Member, PersonId Other);

    private static async Task<Setup> NewSetupAsync()
    {
        var inner = new FakeEventStore();
        var owner = PersonId.New();
        var member = PersonId.New();
        var other = PersonId.New();
        foreach (var person in new[] { member, other })
        {
            await inner.AppendAsync(
                person.Value, ExpectedVersion.NoStream, TestActor.Value,
                [new PersonRegistered(person, "Pilot", new ContactDetails { Email = $"{person.Value}@example.com" }, null, Now)],
                TestContext.Current.CancellationToken);
        }

        var group = PilotGroupId.New();
        await inner.AppendAsync(
            group.Value, ExpectedVersion.NoStream, TestActor.Value, [new PilotGroupCreated(group, owner, "NZ Pilots", [member], Now)],
            TestContext.Current.CancellationToken);
        return new Setup(new AppendFailingEventStore(inner), new FakeCurrentUser(IsAuthenticated: true, PersonId: owner), group, member, other);
    }

    private static void ShouldBeRefused<T>(Result<T> result) =>
        (result.IsFailure, result.Code).Should().Be((true, AppendFailingEventStore.DefaultCode));

    [Fact]
    public async Task CreatePilotGroup_surfaces_a_refused_append()
    {
        var s = await NewSetupAsync();
        var handler = new CreatePilotGroupHandler(s.Store, new FakePeopleQuery(), s.User, new FakeClock(Now));

        ShouldBeRefused(await handler.HandleAsync(new CreatePilotGroup("Fresh", []), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddPilotGroupMember_surfaces_a_refused_append()
    {
        var s = await NewSetupAsync();
        var handler = new AddPilotGroupMemberHandler(s.Store, s.User, new FakeClock(Now));

        ShouldBeRefused(await handler.HandleAsync(new AddPilotGroupMember(s.Group, s.Other), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RemovePilotGroupMember_surfaces_a_refused_append()
    {
        var s = await NewSetupAsync();
        var handler = new RemovePilotGroupMemberHandler(s.Store, s.User, new FakeClock(Now));

        ShouldBeRefused(await handler.HandleAsync(new RemovePilotGroupMember(s.Group, s.Member), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeletePilotGroup_surfaces_a_refused_append()
    {
        var s = await NewSetupAsync();
        var handler = new DeletePilotGroupHandler(s.Store, s.User, new FakeClock(Now));

        ShouldBeRefused(await handler.HandleAsync(new DeletePilotGroup(s.Group), TestContext.Current.CancellationToken));
    }
}
