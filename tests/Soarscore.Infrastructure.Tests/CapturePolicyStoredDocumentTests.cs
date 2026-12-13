// A competition summary stored before a capture-policy mode was removed must still read, as organisers-only.

using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class CapturePolicyStoredDocumentTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    [Theory]
    [InlineData("\"AnyRegisteredPerson\"")]
    [InlineData("99")]
    [InlineData("null")]
    public void A_stored_summary_with_an_unrecognised_capture_mode_reads_as_organisers_only(string storedMode)
    {
        var json = "{\"capturePolicy\":{\"mode\":" + storedMode + "}}";

        var summary = fixture.ReadStoredDocument<CompetitionSummary>(json);

        summary.CapturePolicy!.Mode.Should().Be(CapturePolicyMode.OrganisersOnly);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresCapturePolicyStoredDocumentTests(PostgresFixture fixture) : CapturePolicyStoredDocumentTests<PostgresFixture>(fixture);

public sealed class SqliteCapturePolicyStoredDocumentTests(SqliteFixture fixture) : CapturePolicyStoredDocumentTests<SqliteFixture>(fixture);
