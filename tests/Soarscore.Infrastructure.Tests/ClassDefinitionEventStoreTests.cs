// Class-definition adoption against a real store, on both backends, calling the
// handlers directly.

using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class ClassDefinitionEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    // F5K: the richest event payload — every ScoreTerm subtype, a ParameterRef in a
    // piecewise origin, and cumulative bands.
    private static readonly ClassDefinition RichestDefinition = Corpus.All.Single(c => c.FileName == "40-f5k").Definition;

    [Fact]
    public async Task Publish_then_GetClassDefinition_round_trips_the_full_definition()
    {
        var handler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await handler.HandleAsync(new PublishClassDefinition(RichestDefinition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var getHandler = new GetClassDefinitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetClassDefinition(published.Value), TestContext.Current.CancellationToken);

        fetched.IsSuccess.Should().BeTrue();

        // Compare by content hash: ImmutableArray equality is reference-based, so a
        // round trip is a canonical-JSON question.
        ClassDefinitionHashing.ComputeContentHash(fetched.Value).Should().Be(published.Value);
    }

    // The richest payload plus a whenNotRecorded assumption on each task's first
    // metric: a Flag assumed true, a Number assumed 0.
    private static readonly ClassDefinition WhenNotRecordedDefinition = WithWhenNotRecorded(RichestDefinition);

    private static ClassDefinition WithWhenNotRecorded(ClassDefinition definition) => definition with
    {
        Phases = [.. definition.Phases
            .Select(p => p with
            {
                Tasks = [.. p.Tasks
                    .Select(t => t with
                    {
                        Metrics = [.. t.Metrics
                            .Select((m, i) =>
                            {
                                if (i != 0)
                                {
                                    return m;
                                }

                                return m with
                                {
                                    WhenNotRecorded = m.Kind == MeasuredKind.Flag
                                        ? MeasuredValue.Of(true)
                                        : MeasuredValue.Of(0m),
                                };
                            })],
                    })],
            })],
    };

    [Fact]
    public async Task Publish_then_GetClassDefinition_round_trips_whenNotRecorded_assumed_values()
    {
        var handler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await handler.HandleAsync(new PublishClassDefinition(WhenNotRecordedDefinition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var getHandler = new GetClassDefinitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetClassDefinition(published.Value), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        // Content-hash equality against the ORIGINAL definition proves the
        // serialised shape round-trips every whenNotRecorded field.
        ClassDefinitionHashing.ComputeContentHash(fetched.Value).Should().Be(published.Value);

        // And directly: every task's first metric comes back with the assumed
        // value it was published with.
        var metrics = fetched.Value.Phases.SelectMany(p => p.Tasks).Select(t => t.Metrics[0]).ToList();
        metrics.Should().OnlyContain(m => m.WhenNotRecorded != null);
        var publishedMetrics = WhenNotRecordedDefinition.Phases.SelectMany(p => p.Tasks).Select(t => t.Metrics[0]);
        metrics.Should().Equal(publishedMetrics);
    }

    [Fact]
    public async Task Publishing_identical_content_twice_appends_exactly_one_event_and_both_calls_return_the_same_hash()
    {
        var handler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);

        var first = await handler.HandleAsync(new PublishClassDefinition(RichestDefinition), TestContext.Current.CancellationToken);
        var second = await handler.HandleAsync(new PublishClassDefinition(RichestDefinition), TestContext.Current.CancellationToken);

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        second.Value.Should().Be(first.Value);

        var streamId = ClassDefinitionStreamId.From(first.Value);
        var stream = await fixture.EventStore.ReadStreamAsync(streamId, 0, TestContext.Current.CancellationToken);
        stream.Value.Should().ContainSingle();
    }

    // The recorded("startHeight") predicate (5.5.11.7 e, carried by NZ.0.3 c),
    // round-tripped via the NDC F5J definition.

    private static readonly ClassDefinition RecordednessDefinition =
        Corpus.All.Single(c => c.FileName == "85c-nz-f5j-ndc").Definition;

    [Fact]
    public async Task Publish_then_GetClassDefinition_round_trips_the_IsRecorded_predicate()
    {
        var handler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await handler.HandleAsync(new PublishClassDefinition(RecordednessDefinition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var getHandler = new GetClassDefinitionHandler(fixture.EventStore);
        var fetched = await getHandler.HandleAsync(new GetClassDefinition(published.Value), TestContext.Current.CancellationToken);
        fetched.IsSuccess.Should().BeTrue();

        ClassDefinitionHashing.ComputeContentHash(fetched.Value).Should().Be(published.Value);

        var gate = fetched.Value.Phases.SelectMany(p => p.Tasks).Single(t => t.Code == "D").FlightValidWhen;
        gate.Should().BeOfType<AllOf>().Which.Children
            .OfType<IsRecorded>().Should().ContainSingle().Which.MetricRef.Should().Be("startHeight");
    }

    [Fact]
    public async Task Class_library_read_model_dropped_and_fully_replayed_lands_identical()
    {
        var handler = new PublishClassDefinitionHandler(fixture.EventStore, TimeProvider.System, TestActor.CurrentUser);
        var published = await handler.HandleAsync(new PublishClassDefinition(RichestDefinition), TestContext.Current.CancellationToken);
        published.IsSuccess.Should().BeTrue();

        var before = await fixture.ClassLibraryQuery.FindByHashAsync(published.Value, TestContext.Current.CancellationToken);
        before.Should().NotBeNull();

        // Drop the read model's data only — the event log is untouched (LADR-0001 §4.10).
        await fixture.DropDocumentsAsync<ClassDefinitionSummary>(TestContext.Current.CancellationToken);

        var afterDrop = await fixture.ClassLibraryQuery.FindByHashAsync(published.Value, TestContext.Current.CancellationToken);
        afterDrop.Should().BeNull();

        // Replay the whole log through the same Inline projection, on demand —
        // never the continuously-running async daemon (LADR-0001 §2).
        await fixture.RebuildProjectionAsync("ClassDefinitionSummaryProjection", TestContext.Current.CancellationToken);

        var afterRebuild = await fixture.ClassLibraryQuery.FindByHashAsync(published.Value, TestContext.Current.CancellationToken);
        afterRebuild.Should().Be(before);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresClassDefinitionEventStoreTests(PostgresFixture fixture) : ClassDefinitionEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteClassDefinitionEventStoreTests(SqliteFixture fixture) : ClassDefinitionEventStoreTests<SqliteFixture>(fixture);
