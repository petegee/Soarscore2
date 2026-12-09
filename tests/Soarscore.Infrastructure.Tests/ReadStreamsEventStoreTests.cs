// ReadStreamsAsync must equal per-stream ReadStreamAsync on every backend.

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class ReadStreamsEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly DateTimeOffset At = new(2026, 8, 5, 0, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Batched_read_equals_per_stream_reads_in_version_order_with_actor_and_position()
    {
        var actor = Actor.ForPerson(PersonId.New(), "test-provider", "read-streams-subject");
        var first = await AppendPersonAsync("Ada", renames: 2, actor);
        var second = await AppendPersonAsync("Grace", renames: 0, actor);
        var third = await AppendPersonAsync("Edsger", renames: 3, actor);
        var missing = Guid.NewGuid();
        Guid[] ids = [first, missing, second, third];

        var batched = await fixture.EventStore.ReadStreamsAsync(ids, Token);

        batched.IsSuccess.Should().BeTrue();
        batched.Value.Keys.Should().BeEquivalentTo(ids);
        foreach (var id in ids)
        {
            var single = await fixture.EventStore.ReadStreamAsync(id, 0, Token);
            batched.Value[id].Should().Equal(single.Value);
        }

        batched.Value[missing].Should().BeEmpty();
        batched.Value[third].Select(r => r.Version).Should().Equal(1, 2, 3, 4);
        batched.Value[third].Should().OnlyContain(r => r.Actor == actor && r.Position > 0);
    }

    [Fact]
    public async Task Any_empty_stream_id_fails_the_whole_call()
    {
        var real = await AppendPersonAsync("Hedy", renames: 0, TestActor.Value);

        var result = await fixture.EventStore.ReadStreamsAsync([real, Guid.Empty], Token);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("eventStore.emptyStreamId");
    }

    [Fact]
    public async Task An_empty_id_set_succeeds_with_an_empty_result()
    {
        var result = await fixture.EventStore.ReadStreamsAsync([], Token);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Duplicate_ids_collapse_to_one_key()
    {
        var id = await AppendPersonAsync("Katherine", renames: 1, TestActor.Value);

        var result = await fixture.EventStore.ReadStreamsAsync([id, id, id], Token);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle().Which.Key.Should().Be(id);
        result.Value[id].Should().HaveCount(2);
    }

    private async Task<Guid> AppendPersonAsync(string name, int renames, Actor actor)
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(
            id, name, new ContactDetails { Email = $"{id.Value}@read-streams.test" }, null, At);
        IDomainEvent[] events =
        [
            registered,
            .. Enumerable.Range(1, renames).Select(n => new PersonRenamed($"{name} {n}", At.AddMinutes(n))),
        ];

        var appended = await fixture.EventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, actor, events, Token);
        appended.IsSuccess.Should().BeTrue();
        return id.Value;
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresReadStreamsEventStoreTests(PostgresFixture fixture)
    : ReadStreamsEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteReadStreamsEventStoreTests(SqliteFixture fixture)
    : ReadStreamsEventStoreTests<SqliteFixture>(fixture);
