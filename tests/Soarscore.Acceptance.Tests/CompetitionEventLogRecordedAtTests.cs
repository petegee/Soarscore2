// kanban/completed/event-log-recorded-at.md acceptance: over real HTTP,
// GET /competition-event-log returns recordedAt (a UTC instant) on every event
// of every stream, with and without includePayload, and the OpenAPI document
// lists the field. Pins the wire, not just the view type. Runs on whichever
// store SOARSCORE_TEST_STORE selects.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Acceptance.Tests;

public sealed class CompetitionEventLogRecordedAtTests
{
    private static string Pete => TestJwt.ForPerson(AuthActors.Organiser);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_event_on_the_wire_carries_a_utc_recordedAt(bool includePayload)
    {
        var slug = Guid.NewGuid().ToString("N");
        var contentHash = await AuthApi.PostCommandAsync<string>(
            Pete, "/publish-class-definition",
            new PublishClassDefinition(Corpus.All.Single(c => c.FileName == "30-f5j").Definition));
        var competitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            Pete, "/create-competition",
            new CreateCompetition($"EventLogTime {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        var response = await AuthApi.GetAsync(
            Pete, new Uri($"/competition-event-log?id={competitionId.Value}&includePayload={includePayload}", UriKind.RelativeOrAbsolute));
        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var events = doc.RootElement.GetProperty("streams").EnumerateArray()
            .SelectMany(s => s.GetProperty("events").EnumerateArray())
            .ToList();
        events.Should().NotBeEmpty();
        foreach (var e in events)
        {
            var recordedAt = e.GetProperty("recordedAt").GetDateTimeOffset();
            recordedAt.Offset.Should().Be(TimeSpan.Zero);
            recordedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        }
    }

    [Fact]
    public async Task The_openapi_document_lists_recordedAt_on_the_event_view()
    {
        var response = await AcceptanceFixture.Client.GetAsync(new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var properties = doc.RootElement.GetProperty("components").GetProperty("schemas")
            .GetProperty("EventLogEventView").GetProperty("properties");
        properties.TryGetProperty("recordedAt", out _).Should().BeTrue();
    }
}
