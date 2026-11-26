// Step definitions for Features/Scoring/normalised_term_breakdown.feature. Real
// HTTP against the real Soarscore.Api (AcceptanceFixture.Client), the same
// discipline CapturingAScoreSteps.cs established.
//
// A self-contained [Binding] class with deliberately distinct Given/When
// phrasing: Reqnroll binds step regexes assembly-wide, so this class must not
// reuse another feature's step text (ScoringACompetitionSteps.cs's header
// records why).
//
// NZ Class M ALES 200 is the class whose landing bonus is added AFTER
// normalising (NZ.7.4(b)(v), table at NZ.4.13): a 1 m landing awards 50. Its
// task D gate (damagedAndNotSafelyFlyable and touchedByCompetitor both false)
// is open unless a flag says otherwise, and landedWithin75m's absence resolves
// to within. F5J is the counter-case: its ScoreNormalised list is empty, so its
// normalised breakdown is always empty.

using System.Globalization;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class NormalisedTermBreakdownSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition AlesDefinition =
        Corpus.All.Single(c => c.FileName == "80-nz-m-ales200").Definition;

    private static readonly ClassDefinition F5JDefinition =
        Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private GroupScoreView? groupView;

    // ---------------------------------------------------------------- Given

    [Given(@"^an ALES 200 competition of (\d+) competitors drawn for one round$")]
    public Task GivenAnAlesCompetitionOfCompetitorsDrawnForOneRound(int count) =>
        SeedCompetitionAsync(AlesDefinition, count, bindGroupSize: true);

    [Given(@"^an F5J competition of (\d+) competitors drawn for one round$")]
    public Task GivenAnF5JCompetitionOfCompetitorsDrawnForOneRound(int count) =>
        SeedCompetitionAsync(F5JDefinition, count, bindGroupSize: false);

    // ----------------------------------------------------------------- When

    [When(@"^the scorer records an ALES flight for competitor (\d+) with a flight time of (\d+) seconds and a landing of (\d+) metres$")]
    public Task WhenTheScorerRecordsAnAlesFlight(int competitorOrdinal, int seconds, int landing) =>
        RecordAlesFlightAsync(competitorOrdinal, seconds, landing, touched: false);

    [When(@"^the scorer records an ALES flight for competitor (\d+) with a flight time of (\d+) seconds, a landing of (\d+) metres and a touch by the competitor$")]
    public Task WhenTheScorerRecordsATouchedAlesFlight(int competitorOrdinal, int seconds, int landing) =>
        RecordAlesFlightAsync(competitorOrdinal, seconds, landing, touched: true);

    [When(@"^the scorer records only a (\d+) metre ALES landing for competitor (\d+)$")]
    public async Task WhenTheScorerRecordsOnlyAnAlesLanding(int landing, int competitorOrdinal)
    {
        var entryId = await OpenEntryWithFlightAsync(competitorOrdinal);
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(landing));
    }

    [When(@"^the scorer records a full F5J flight for competitor (\d+) with a flight time of (\d+) seconds and no landing$")]
    public async Task WhenTheScorerRecordsAFullF5JFlight(int competitorOrdinal, int seconds)
    {
        var entryId = await OpenEntryWithFlightAsync(competitorOrdinal);

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(seconds));
        await CaptureAsync(entryId, "startHeight", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "overflySeconds", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(0m));
        await CaptureAsync(entryId, "landedWithin75m", MeasuredValue.Of(true));
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^competitor (\d+)'s flight carries a normalised term keyed by (\w+) worth ([\d.]+) points consuming ([\d.]+)$")]
    public async Task ThenCompetitorsFlightCarriesANormalisedTerm(
        int competitorOrdinal, string metricRef, string points, string consumed)
    {
        var flight = (await RowForAsync(competitorOrdinal)).Flights.Should().ContainSingle().Subject;
        var term = flight.NormalisedTerms.Should()
            .ContainSingle(t => t.MetricRef == metricRef, $"the {metricRef} term is surfaced").Subject;

        term.Points.Should().Be(decimal.Parse(points, CultureInfo.InvariantCulture));
        term.MetricConsumed.Should().Be(decimal.Parse(consumed, CultureInfo.InvariantCulture));
    }

    [Then(@"^competitor (\d+)'s raw score is ([\d.]+) with a pre-normalisation score of ([\d.]+)$")]
    public async Task ThenCompetitorsScores(int competitorOrdinal, string raw, string preNormalisation)
    {
        var row = await RowForAsync(competitorOrdinal);
        row.RawScore.Should().Be(decimal.Parse(raw, CultureInfo.InvariantCulture));
        row.PreNormalisationScore.Should().Be(decimal.Parse(preNormalisation, CultureInfo.InvariantCulture));
    }

    [Then(@"^the landing appears only in the normalised terms of competitor (\d+)'s flight, never in the terms$")]
    public async Task ThenTheLandingAppearsOnlyInTheNormalisedTerms(int competitorOrdinal)
    {
        var flight = (await RowForAsync(competitorOrdinal)).Flights.Should().ContainSingle().Subject;

        flight.NormalisedTerms.Should().ContainSingle(t => t.MetricRef == "landingDistance");
        flight.Terms.Should().NotContain(t => t.MetricRef == "landingDistance");
    }

    [Then(@"^competitor (\d+)'s row has no flights and carries no normalised terms$")]
    public async Task ThenCompetitorsRowHasNoFlights(int competitorOrdinal)
    {
        var row = await RowForAsync(competitorOrdinal);
        row.State.Should().Be(TaskResultState.NoResult);
        row.Flights.Should().BeEmpty();
    }

    [Then(@"^competitor (\d+)'s flight carries no normalised terms$")]
    public async Task ThenCompetitorsFlightCarriesNoNormalisedTerms(int competitorOrdinal)
    {
        var flight = (await RowForAsync(competitorOrdinal)).Flights.Should().ContainSingle().Subject;
        flight.NormalisedTerms.Should().BeEmpty();
        flight.Terms.Should().NotBeEmpty();
    }

    // --------------------------------------------------------------- helpers

    private async Task SeedCompetitionAsync(ClassDefinition definition, int count, bool bindGroupSize)
    {
        var slug = Guid.NewGuid().ToString("N");
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/create-competition",
            new CreateCompetition(
                $"Normalised Terms {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-normalised-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }

        // NZ Class M leaves groupSize to the CD, so the draw cannot resolve
        // MinPerGroup without it; F5J fixes its own minimum.
        if (bindGroupSize)
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/bind-parameter",
                new BindParameter(this.competitionId, "groupSize", MeasuredValue.Of(count), "The contest director"));
        }

        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, 1));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    private async Task RecordAlesFlightAsync(int competitorOrdinal, decimal seconds, decimal landing, bool touched)
    {
        var entryId = await OpenEntryWithFlightAsync(competitorOrdinal);

        await CaptureAsync(entryId, "flightTime", MeasuredValue.Of(seconds));
        await CaptureAsync(entryId, "landingDistance", MeasuredValue.Of(landing));
        await CaptureAsync(entryId, "damagedAndNotSafelyFlyable", MeasuredValue.Of(false));
        await CaptureAsync(entryId, "touchedByCompetitor", MeasuredValue.Of(touched));
        await CaptureAsync(entryId, "landedWithin75m", MeasuredValue.Of(true));
    }

    private async Task<EntryId> OpenEntryWithFlightAsync(int competitorOrdinal)
    {
        var groupId = await ResolveGroupIdAsync();
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, groupId, this.competitors[competitorOrdinal - 1]));

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId));
        return entryId;
    }

    private static async Task CaptureAsync(EntryId entryId, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, 1, metric, value));

    private async Task<GroupId> ResolveGroupIdAsync()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == 1)
            .TaskRounds.Single().Groups.Single(g => g.Ordinal == 1).Id;
    }

    private async Task<CompetitorTaskResultView> RowForAsync(int competitorOrdinal)
    {
        this.groupView ??= (await ApiClient.GetAsync<List<GroupScoreView>>(
            Client,
            new Uri(
                $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1",
                UriKind.RelativeOrAbsolute))).Single();

        return this.groupView.Results.Single(r => r.CompetitorRef == this.competitors[competitorOrdinal - 1]);
    }
}
