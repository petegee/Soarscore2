// kanban/completed/ui_protect-scoring-team.md WI-3 — the handler proves the
// compound intent is ONE append (and NO append on a clean no-op), that skipped
// withdrawals ride Result.Advisories, and that every decide defect survives
// load→decide→append unchanged.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Xunit;
using FakeClock = Soarscore.Application.Tests.Common.Competitions.FakeClock;
using FakeEventStore = Soarscore.Application.Tests.Common.Competitions.FakeEventStore;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class ProtectScoringTeamCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 2, 9, 0, 0, TimeSpan.Zero);

    private static (FakeEventStore Store, CompetitionId CompetitionId) SeedCompetition()
    {
        var store = new FakeEventStore();
        var id = CompetitionId.New();
        var definition = ClassDefinitionFixtures.Minimal();
        var created = new CompetitionCreated(
            id, "Teams Comp 2026", "Auckland", new DateOnly(2026, 9, 12), new DateOnly(2026, 9, 13),
            "1", new AdoptedRules
            {
                Definition = definition,
                SourceClassId = "content-hash-synthetic",
                SourceVersion = definition.Version,
                AdoptedAt = Now,
            }, Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return (store, id);
    }

    private static CompetitorId Register(FakeEventStore store, CompetitionId competitionId)
    {
        var read = store.ReadStreamAsync(competitionId.Value, 0, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        var competitor = new Competitor
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = read.Value.Count,
            RegisteredAt = Now,
        };
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(read.Value.Count), TestActor.Value,
            [new CompetitorRegistered(competitor, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return competitor.Id;
    }

    private static async Task<ScoringTeamId> DefineTeam(
        FakeEventStore store, CompetitionId competitionId, string name = "Kahu")
    {
        var handler = new DefineScoringTeamHandler(store, new FakeClock(Now), TestActor.CurrentUser);
        var result = await handler.HandleAsync(
            new DefineScoringTeam(competitionId, name), TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue(result.Code ?? "team defined");
        return result.Value;
    }

    private static async Task Assign(
        FakeEventStore store, CompetitionId competitionId, CompetitorId competitorRef, ScoringTeamId teamRef)
    {
        var handler = new AssignScoringTeamMembershipHandler(store, new FakeClock(Now), TestActor.CurrentUser);
        var result = await handler.HandleAsync(
            new AssignScoringTeamMembership(competitionId, competitorRef, teamRef, true),
            TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue(result.Code ?? "membership assigned");
    }

    private static void Withdraw(FakeEventStore store, CompetitionId competitionId, CompetitorId competitorRef)
    {
        var read = store.ReadStreamAsync(competitionId.Value, 0, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        store.AppendAsync(competitionId.Value, ExpectedVersion.Exact(read.Value.Count), TestActor.Value,
            [new CompetitorWithdrawn(competitorRef, Now)], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    private static ProtectScoringTeamHandler Handler(FakeEventStore store) =>
        new(store, new FakeClock(Now), TestActor.CurrentUser);

    private static int StreamLength(FakeEventStore store, CompetitionId competitionId) =>
        store.Streams[competitionId.Value].Count;

    [Fact]
    public async Task First_press_appends_one_compound_event_batch_and_returns_the_group_id()
    {
        var (store, competitionId) = SeedCompetition();
        var first = Register(store, competitionId);
        var second = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, first, teamRef);
        await Assign(store, competitionId, second, teamRef);

        var before = StreamLength(store, competitionId);
        var appendsBefore = store.AppendCallCount;
        var result = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue(result.Code ?? "protected");
        store.AppendCallCount.Should().Be(appendsBefore + 1);
        StreamLength(store, competitionId).Should().Be(before + 3);

        var stream = store.Streams[competitionId.Value];
        stream[^3].Should().BeOfType<ProtectionGroupDefined>();
        stream[^2].Should().BeOfType<ProtectionGroupMemberAdded>();
        stream[^1].Should().BeOfType<ProtectionGroupMemberAdded>();
        result.Value.Should().Be(((ProtectionGroupDefined)stream[^3]).Group.Id);
    }

    [Fact]
    public async Task Second_press_is_a_no_op_that_appends_nothing_and_returns_the_same_id()
    {
        var (store, competitionId) = SeedCompetition();
        var member = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, member, teamRef);

        var first = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);
        var afterFirst = StreamLength(store, competitionId);
        var appendsAfterFirst = store.AppendCallCount;

        var second = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        second.IsSuccess.Should().BeTrue(second.Code ?? "no-op succeeded");
        second.Value.Should().Be(first.Value);
        store.AppendCallCount.Should().Be(appendsAfterFirst);
        StreamLength(store, competitionId).Should().Be(afterFirst);
    }

    [Fact]
    public async Task Top_up_appends_exactly_the_missing_member()
    {
        var (store, competitionId) = SeedCompetition();
        var first = Register(store, competitionId);
        var second = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, first, teamRef);

        var initial = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        await Assign(store, competitionId, second, teamRef);
        var before = StreamLength(store, competitionId);
        var appendsBefore = store.AppendCallCount;
        var topUp = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        topUp.IsSuccess.Should().BeTrue(topUp.Code ?? "topped up");
        topUp.Value.Should().Be(initial.Value);
        store.AppendCallCount.Should().Be(appendsBefore + 1);
        StreamLength(store, competitionId).Should().Be(before + 1);
        var added = store.Streams[competitionId.Value][^1]
            .Should().BeOfType<ProtectionGroupMemberAdded>().Which;
        added.Membership.CompetitorRef.Should().Be(second);
        added.Membership.GroupRef.Should().Be(initial.Value);
    }

    [Fact]
    public async Task Skipped_withdrawals_ride_the_success_as_subject_bearing_advisories()
    {
        var (store, competitionId) = SeedCompetition();
        var live = Register(store, competitionId);
        var gone = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, live, teamRef);
        await Assign(store, competitionId, gone, teamRef);
        Withdraw(store, competitionId, gone);

        var result = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue(result.Code ?? "protected");
        result.Advisories.Should().ContainSingle();
        var advisory = result.Advisories[0];
        advisory.Code.Should().Be("protectScoringTeam.memberSkippedWithdrawn");
        advisory.Subjects.Should().ContainSingle();
        var subject = advisory.Subjects![0];
        subject.Kind.Should().Be("competitor");
        subject.Id.Should().Be(gone.Value);
    }

    [Fact]
    public async Task A_no_op_still_carries_the_state_derived_advisories()
    {
        var (store, competitionId) = SeedCompetition();
        var live = Register(store, competitionId);
        var gone = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, live, teamRef);
        await Assign(store, competitionId, gone, teamRef);
        Withdraw(store, competitionId, gone);

        await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);
        var noOp = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        noOp.IsSuccess.Should().BeTrue();
        noOp.Advisories.Should().ContainSingle()
            .Which.Subjects![0].Id.Should().Be(gone.Value);
    }

    [Fact]
    public async Task Decide_defects_propagate_intact()
    {
        var (store, competitionId) = SeedCompetition();

        var unknownTeam = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, ScoringTeamId.New()), TestContext.Current.CancellationToken);
        unknownTeam.Code.Should().Be("protectScoringTeam.teamNotFound");

        var teamRef = await DefineTeam(store, competitionId);
        var appendsBefore = store.AppendCallCount;
        var empty = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);
        empty.Code.Should().Be("protectScoringTeam.noLiveMembers");

        var unknownCompetition = await Handler(store).HandleAsync(
            new ProtectScoringTeam(CompetitionId.New(), teamRef), TestContext.Current.CancellationToken);
        unknownCompetition.Code.Should().Be("competition.notFound");

        store.AppendCallCount.Should().Be(appendsBefore);
    }

    [Fact]
    public async Task A_live_phase_refuses_the_whole_command()
    {
        var (store, competitionId) = SeedCompetition();
        var member = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, member, teamRef);

        var read = await store.ReadStreamAsync(
            competitionId.Value, 0, TestContext.Current.CancellationToken);
        var competition = read.Value.Select(r => r.Event).Aggregate(
            (Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;
        var drawn = competition.DrawPhase(1, [], Now);
        drawn.IsSuccess.Should().BeTrue(drawn.Code ?? "drawn");
        await store.AppendAsync(
            competitionId.Value, ExpectedVersion.Exact(read.Value.Count), TestActor.Value, [drawn.Value],
            TestContext.Current.CancellationToken);

        var appendsBefore = store.AppendCallCount;
        var result = await Handler(store).HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        result.Code.Should().Be("protectScoringTeam.drawExists");
        store.AppendCallCount.Should().Be(appendsBefore);
    }

    [Fact]
    public async Task An_append_failure_propagates()
    {
        var (store, competitionId) = SeedCompetition();
        var member = Register(store, competitionId);
        var other = Register(store, competitionId);
        var teamRef = await DefineTeam(store, competitionId);
        await Assign(store, competitionId, member, teamRef);
        await Assign(store, competitionId, other, teamRef);

        // A read that happened before the last append landed: the handler's
        // ExpectedVersion.Exact is stale by the time it appends. The truncated
        // read still holds one membership, so the decide succeeds and the
        // failure is the append's, not the decide's.
        var stale = new StaleReadEventStore(store, competitionId.Value, StreamLength(store, competitionId) - 1);
        var handler = new ProtectScoringTeamHandler(stale, new FakeClock(Now), TestActor.CurrentUser);

        var result = await handler.HandleAsync(
            new ProtectScoringTeam(competitionId, teamRef), TestContext.Current.CancellationToken);

        result.Code.Should().Be("eventStore.concurrencyConflict");
    }

    /// <summary>Mirrors the private double in DrawPhaseHandlerTests / RegisterCompetitorHandlerTests.</summary>
    private sealed class StaleReadEventStore(IEventStore inner, Guid staleStreamId, int visibleCount) : IEventStore
    {
        public Task<Result<long>> AppendAsync(
            Guid streamId, ExpectedVersion expected, Actor actor, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default) =>
            inner.AppendAsync(streamId, expected, actor, events, cancellationToken);

        public async Task<Result<IReadOnlyList<RecordedEvent>>> ReadStreamAsync(
            Guid streamId, long fromVersion, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadStreamAsync(streamId, fromVersion, cancellationToken);
            if (read.IsFailure || streamId != staleStreamId)
            {
                return read;
            }

            return Result<IReadOnlyList<RecordedEvent>>.Success([.. read.Value.Take(visibleCount)]);
        }

        public Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<RecordedEvent>>>> ReadStreamsAsync(
            IReadOnlyCollection<Guid> streamIds, CancellationToken cancellationToken = default) =>
            inner.ReadStreamsAsync(streamIds, cancellationToken);

        public Task<Result<IReadOnlyList<RecordedEvent>>> ReadAllAsync(
            long fromPosition, int batchSize, CancellationToken cancellationToken = default) =>
            inner.ReadAllAsync(fromPosition, batchSize, cancellationToken);
    }
}
