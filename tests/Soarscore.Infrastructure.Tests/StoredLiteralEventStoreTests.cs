// A published class definition's literal values are stored as JSON strings on every backend, and
// the earlier shape with bare JSON numbers still reads.

using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class StoredLiteralEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly ClassDefinition Seed = Corpus.All.Single(c => c.FileName == "40-f5k").Definition;

    // An integer literal, a fractional literal and a parameter reference, each in its own slot.
    private static readonly ClassDefinition Definition = Seed with
    {
        Reflight = Seed.Reflight with { MinNewGroupSize = new NumberOrParam.Literal(599m) },
        Phases =
        [
            Seed.Phases[0] with
            {
                Validity = Seed.Phases[0].Validity with { MinRounds = new NumberOrParam.Literal(0.5m) },
                Promotion = new PromotionRule { Kind = PromotionKind.TopN, TopN = new NumberOrParam.Ref("topN") },
            },
            .. Seed.Phases.Skip(1),
        ],
    };

    private static readonly ClassDefinitionPublished Event = new(
        ClassDefinitionHashing.ComputeContentHash(Definition), Definition, DateTimeOffset.UnixEpoch);

    [Fact]
    public void A_stored_definition_reads_back_equal()
    {
        var read = fixture.ReadStoredEvent<ClassDefinitionPublished>(fixture.WriteStoredEvent(Event));

        ClassDefinitionHashing.ComputeContentHash(read.Definition).Should().Be(Event.ContentHash);
        read.Definition.Reflight.MinNewGroupSize.Should().Be(new NumberOrParam.Literal(599m));
        read.Definition.Phases[0].Validity.MinRounds.Should().Be(new NumberOrParam.Literal(0.5m));
        read.Definition.Phases[0].Promotion!.TopN.Should().Be(new NumberOrParam.Ref("topN"));
    }

    [Fact]
    public void A_stored_definition_holds_each_literal_as_a_string()
    {
        var stored = JsonNode.Parse(fixture.WriteStoredEvent(Event))!["definition"]!;

        stored["reflight"]!["minNewGroupSize"]!.GetValueKind().Should().Be(JsonValueKind.String);
        stored["reflight"]!["minNewGroupSize"]!.GetValue<string>().Should().Be("599");
        stored["phases"]![0]!["validity"]!["minRounds"]!.GetValue<string>().Should().Be("0.5");
        stored["phases"]![0]!["promotion"]!["topN"]!["param"]!.GetValue<string>().Should().Be("topN");
    }

    [Fact]
    public void A_payload_written_with_bare_numbers_still_reads()
    {
        var payload = JsonNode.Parse(fixture.WriteStoredEvent(Event))!;
        payload["definition"]!["reflight"]!["minNewGroupSize"] = JsonValue.Create(599m);
        payload["definition"]!["phases"]![0]!["validity"]!["minRounds"] = JsonValue.Create(0.5m);

        var read = fixture.ReadStoredEvent<ClassDefinitionPublished>(payload.ToJsonString());

        ClassDefinitionHashing.ComputeContentHash(read.Definition).Should().Be(Event.ContentHash);
    }

    [Fact]
    public void A_stored_literal_keeps_its_exact_decimal_value()
    {
        var odd = Definition with
        {
            Reflight = Definition.Reflight with { MinNewGroupSize = new NumberOrParam.Literal(0.1234567890123456789m) },
        };

        var read = fixture.ReadStoredEvent<ClassDefinitionPublished>(
            fixture.WriteStoredEvent(Event with { Definition = odd }));

        read.Definition.Reflight.MinNewGroupSize.Should().Be(new NumberOrParam.Literal(0.1234567890123456789m));
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresStoredLiteralEventStoreTests(PostgresFixture fixture) : StoredLiteralEventStoreTests<PostgresFixture>(fixture);

public sealed class SqliteStoredLiteralEventStoreTests(SqliteFixture fixture) : StoredLiteralEventStoreTests<SqliteFixture>(fixture);
