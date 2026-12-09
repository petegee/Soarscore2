// Step definitions for the discretionary penalties scenarios. Every step
// drives real HTTP through AuthApi: the Contest Director is Pete (Organiser), and
// the refusal scenario sends the same command as Tama (Competitor). Totals and raw
// scores are read back from competition-result and task-round-result.
//
// The class is the F3K corpus class with its Task C normalised, so a pilot's
// normalised total is the class target (1000) before any penalty, and the penalty's
// arithmetic is read against each pilot's own baseline.

using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed partial class DiscretionaryPenaltiesSteps
{
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

    private static readonly ClassDefinition F3KHigherIsBetter = WithTaskCNormalisation(NormalisationDirection.HigherIsBetter);

    private static readonly ClassDefinition F3KLowerIsBetter = WithTaskCNormalisation(NormalisationDirection.LowerIsBetter);

    private const decimal FlightTime = 170m;

    private const string Reason = "unsporting conduct at the launch point";

    private static string Pete => TestJwt.ForPerson(AuthActors.Organiser);

    private static string Tama => TestJwt.ForPerson(AuthActors.Competitor);

    private static ClassDefinition WithTaskCNormalisation(NormalisationDirection direction) => F3KDefinition with
    {
        Name = $"RC Hand-Launch Gliders (acceptance fixture: Task C normalised {direction})",
        Version = $"FAI F3 Soaring 2025 ed.2 + acceptance discretionary {direction}",
        Phases = [.. F3KDefinition.Phases.Select(p =>
            p with
            {
                Tasks = [.. p.Tasks.Select(t =>
                    t.Code == "C"
                        ? t with { Normalise = new Normalisation { Direction = direction, WinnerScore = 1000 } }
                        : t)],
            })],
    };

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private GroupId groupId;
    private readonly Dictionary<CompetitorId, EntryId> entryIdByCompetitor = [];

    private Dictionary<CompetitorId, decimal> baselineTotals = [];
    private Dictionary<CompetitorId, decimal> baselineRaw = [];
    private Dictionary<CompetitorId, decimal> baselineNormalised = [];

    private HttpResponseMessage? lastResponse;
    private (string Effect, decimal? Amount, string? Reason)? lastPenalty;

    // ---------------------------------------------------------------- Given: competition

    [Given("^a competition adopts a published class whose all-flights task normalises higher-is-better$")]
    public async Task GivenACompetitionAdoptsAClassNormalisingHigherIsBetter() =>
        await CreateCompetitionAsync(F3KHigherIsBetter);

    [Given("^a competition adopts a published class whose all-flights task normalises lower-is-better$")]
    public async Task GivenACompetitionAdoptsAClassNormalisingLowerIsBetter() =>
        await CreateCompetitionAsync(F3KLowerIsBetter);

    // Looked up inside the step: a corpus without the class fails this scenario
    // alone, not every scenario of this class.
    [Given("^a competition adopts the NZ Premier Duration class$")]
    public async Task GivenACompetitionAdoptsTheNzPremierDurationClass() =>
        await CreateCompetitionAsync(
            Corpus.All.Should().ContainSingle(c => c.FileName == "79-nz-c-premier-duration").Which.Definition);

    [Given("^six Premier Duration pilots are registered and drawn for round 1$")]
    public async Task GivenSixPremierDurationPilotsAreRegisteredAndDrawnForRound1()
    {
        await RegisterSixPilotsAsync();
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/draw-phase", new DrawPhase(this.competitionId, 1));
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given("^every Premier Duration pilot flies 10:00 landing within 0.2 metres in round 1$")]
    public async Task GivenEveryPremierDurationPilotFliesInRound1()
    {
        var view = await GetAsync<CompetitionView>($"/competition?id={this.competitionId.Value}");
        var groups = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == 1).TaskRounds.Single().Groups;
        foreach (var group in groups)
        {
            foreach (var competitorRef in group.CompetitorRefs)
            {
                var entryId = await AuthApi.PostCommandAsync<EntryId>(
                    Pete, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, group.Id, competitorRef));
                await AuthApi.PostCommandAsync<EntryId>(Pete, "/open-flight", new OpenFlight(entryId, 1));
                await AuthApi.PostCommandAsync<EntryId>(
                    Pete, "/capture-measurement", new CaptureMeasurement(entryId, 1, "flightTime", MeasuredValue.Of(600m)));
                await AuthApi.PostCommandAsync<EntryId>(
                    Pete, "/capture-measurement", new CaptureMeasurement(entryId, 1, "landingDistance", MeasuredValue.Of(0.2m)));
            }
        }
    }

    [Given("^six pilots are registered and drawn into one group for round 1$")]
    public async Task GivenSixPilotsAreRegisteredAndDrawnIntoOneGroupForRound1()
    {
        await RegisterSixPilotsAsync();

        // Task C is the three-launch all-flights task of the F3K corpus class.
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/draw-phase", new DrawPhase(this.competitionId, 1, ["C"]));
        await AuthApi.PostCommandAsync<CompetitionId>(Pete, "/accept-draw", new AcceptDraw(this.competitionId));

        var view = await GetAsync<CompetitionView>($"/competition?id={this.competitionId.Value}");
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == 1);
        round.TaskRounds.Single().Groups.Should().ContainSingle("the six pilots draw into one group");
        round.TaskRounds.Single().Groups.Single().CompetitorRefs.Should().HaveCount(6);
        this.groupId = round.TaskRounds.Single().Groups.Single().Id;
    }

    [Given(@"^pilot (\d+) has flown flights ([\d, and]+) in round 1$")]
    public async Task GivenPilotHasFlownFlightsInRound1(int pilot, string flightList)
    {
        var competitorRef = this.competitors[pilot - 1];
        foreach (var sequence in ParseFlightList(flightList))
        {
            await FlyAsync(competitorRef, sequence);
        }
    }

    // ---------------------------------------------------------------- When: penalties

    [When(@"^the Contest Director records a discretionary deduction of (\d+) points against pilot (\d+) with the reason ""([^""]*)""$")]
    public async Task WhenTheContestDirectorRecordsADiscretionaryDeduction(decimal points, int pilot, string reason) =>
        await RecordDiscretionaryAsync(pilot, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), null, reason);

    [When(@"^the Contest Director records a discretionary deduction of (\d+) points against pilot (\d+) without a reason$")]
    public async Task WhenTheContestDirectorRecordsADiscretionaryDeductionWithoutAReason(decimal points, int pilot) =>
        await RecordDiscretionaryAsync(pilot, new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), null, null);

    [When(@"^the Contest Director records a discretionary penalty with the undefined effect code (\d+) against pilot (\d+)$")]
    public async Task WhenTheContestDirectorRecordsADiscretionaryPenaltyWithAnUndefinedEffect(int code, int pilot) =>
        await RecordDiscretionaryAsync(pilot, new PenaltyEffectSpec((PenaltyEffect)code), null, Reason);

    [When(@"^the Contest Director records a discretionary disqualification against pilot (\d+) with the reason ""([^""]*)""$")]
    public async Task WhenTheContestDirectorRecordsADiscretionaryDisqualification(int pilot, string reason) =>
        await RecordDiscretionaryAsync(pilot, new PenaltyEffectSpec(PenaltyEffect.Disqualify), null, reason);

    [When(@"^the Contest Director records a discretionary round zero against pilot (\d+) with the reason ""([^""]*)""$")]
    public async Task WhenTheContestDirectorRecordsADiscretionaryRoundZero(int pilot, string reason) =>
        await RecordDiscretionaryAsync(pilot, new PenaltyEffectSpec(PenaltyEffect.ZeroRound), new TaskRoundCoordinate(0, 1, 1), reason);

    [When(@"^the Contest Director records a ""([^""]*)"" penalty against pilot (\d+) in round 1$")]
    public async Task WhenTheContestDirectorRecordsATaskRoundPenalty(string infractionType, int pilot)
    {
        await CaptureBaselineAsync();
        this.lastResponse = await AuthApi.PostAsync(
            Pete,
            "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, infractionType, PenaltyScope.TaskRound, this.competitors[pilot - 1],
                new TaskRoundCoordinate(0, 1, 1), "the contest director"));
    }

    [When(@"^a competitor attempts a discretionary deduction of (\d+) points against pilot (\d+) with the reason ""([^""]*)""$")]
    public async Task WhenACompetitorAttemptsADiscretionaryDeduction(decimal points, int pilot, string reason) =>
        this.lastResponse = await AuthApi.PostAsync(
            Tama,
            "/record-discretionary-penalty",
            new RecordDiscretionaryPenalty(
                this.competitionId, this.competitors[pilot - 1], null,
                new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), reason, "the competitor"));

    [When(@"^the Contest Director records a declared ""([^""]*)"" penalty against pilot (\d+)$")]
    public async Task WhenTheContestDirectorRecordsADeclaredPenalty(string infractionType, int pilot)
    {
        await CaptureBaselineAsync();
        this.lastResponse = await AuthApi.PostAsync(
            Pete,
            "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, infractionType, PenaltyScope.Competition, this.competitors[pilot - 1],
                new TaskRoundCoordinate(0, 1, 1), "the contest director"));
    }

    // ---------------------------------------------------------------- Then: refusals and acceptance

    [Then("^the recording is accepted$")]
    public void ThenTheRecordingIsAccepted()
    {
        this.lastResponse.Should().NotBeNull("a recording must have been attempted");
        this.lastResponse!.IsSuccessStatusCode.Should().BeTrue("the Contest Director's recording should be accepted");
    }

    [Then(@"^the recording is refused with defect ""([^""]*)""$")]
    public async Task ThenTheRecordingIsRefusedWithDefect(string defect)
    {
        this.lastResponse.Should().NotBeNull("a recording must have been attempted");
        this.lastResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest, "the decide function refused the record");
        (await AuthApi.ProblemTitleAsync(this.lastResponse)).Should().Be(defect);
    }

    [Then("^the attempt is refused as forbidden$")]
    public async Task ThenTheAttemptIsRefusedAsForbidden()
    {
        this.lastResponse.Should().NotBeNull("a competitor's attempt must have been made");
        this.lastResponse!.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemTitleAsync(this.lastResponse)).Should().Be("auth.forbidden");
    }

    // ---------------------------------------------------------------- Then: scoring

    [Then(@"^pilot (\d+)'s total is (\d+) points lower than before the penalty$")]
    public async Task ThenPilotsTotalIsLowerThanBeforeThePenalty(int pilot, decimal points)
    {
        var competitorRef = this.competitors[pilot - 1];
        (await TotalFor(competitorRef)).Should().Be(
            this.baselineTotals[competitorRef] - points,
            "a discretionary deduction takes its points from the normalised total");
    }

    [Then(@"^pilot (\d+)'s total is (\d+) points$")]
    public async Task ThenPilotsTotalIs(int pilot, decimal points) =>
        (await TotalFor(this.competitors[pilot - 1])).Should().Be(points);

    [Then("^no pilot's total is below zero$")]
    public async Task ThenNoPilotsTotalIsBelowZero()
    {
        var view = await GetAsync<CompetitionScoreView>($"/competition-result?competitionRef={this.competitionId.Value}");
        view.Scores.Should().OnlyContain(s => s.Score >= 0m, "the class floors its total at zero");
    }

    [Then(@"^pilot (\d+)'s raw score for round 1 is unchanged$")]
    public async Task ThenPilotsRawScoreForRound1IsUnchanged(int pilot)
    {
        var competitorRef = this.competitors[pilot - 1];
        var row = await RowFor(competitorRef);
        row.PreNormalisationScore.Should().Be(
            this.baselineRaw[competitorRef],
            "a discretionary deduction applies after normalisation, so the raw score it leaves is the pilot's own");
    }

    [Then("^no pilot's round 1 normalised score has changed$")]
    public async Task ThenNoPilotsRound1NormalisedScoreHasChanged()
    {
        var groups = await GetAsync<List<GroupScoreView>>(RoundOneUrl());
        groups.SelectMany(g => g.Results).ToDictionary(r => r.CompetitorRef, r => r.RawScore)
            .Should().BeEquivalentTo(this.baselineNormalised, "a deduction comes off the competition total");
    }

    [Then(@"^pilot (\d+)'s round 1 score is zeroed$")]
    public async Task ThenPilotsRound1ScoreIsZeroed(int pilot)
    {
        var row = await RowFor(this.competitors[pilot - 1]);
        row.State.Should().Be(TaskResultState.NoResult, "a discretionary zero removes the pilot's score for the named round");
        row.RawScore.Should().Be(0m);
    }

    [Then(@"^pilot (\d+) is marked disqualified and holds no placing$")]
    public async Task ThenPilotIsMarkedDisqualifiedAndHoldsNoPlacing(int pilot)
    {
        var view = await GetAsync<CompetitionScoreView>($"/competition-result?competitionRef={this.competitionId.Value}");
        var score = view.Scores.Single(s => s.CompetitorRef == this.competitors[pilot - 1]);
        score.Disqualified.Should().BeTrue();
        score.Placing.Should().BeNull("a disqualified competitor holds no placing");
    }

    // ---------------------------------------------------------------- Then: event log

    [Then("^the event log's latest penalty names the effect, the amount and the reason$")]
    public async Task ThenTheEventLogsLatestPenaltyNamesTheEffectAmountAndReason()
    {
        this.lastPenalty.Should().NotBeNull("a discretionary penalty must have been recorded");
        var (effect, amount, reason) = this.lastPenalty!.Value;
        var amountValue = amount!.Value;

        using var doc = await EventLogAsync(includePayload: true);
        var latest = LatestPenalty(doc);

        var summary = latest.GetProperty("summary").GetString() ?? string.Empty;
        summary.Should().Contain(reason!, "the summary carries the reason");
        var summaryAmount = SummaryAmountRegex.Match(summary).Groups["amount"];
        summaryAmount.Success.Should().BeTrue("the summary carries the amount");
        decimal.Parse(summaryAmount.Value, NumberStyles.Number, CultureInfo.InvariantCulture)
            .Should().Be(amountValue, "the summary carries the exact amount");
        summary.ToUpperInvariant().Should().Contain("DEDUCT", "the summary carries the effect");

        var payload = latest.GetProperty("payload");
        ContainsString(payload, reason!).Should().BeTrue("the payload carries the reason");
        ContainsString(payload, effect).Should().BeTrue("the payload carries the effect");
        ContainsNumber(payload, amountValue).Should().BeTrue("the payload carries the amount");
    }

    [Then(@"^the event log's latest penalty summary is ""([^""]*)""$")]
    public async Task ThenTheEventLogsLatestPenaltySummaryIs(string expected)
    {
        using var doc = await EventLogAsync(includePayload: false);
        LatestPenalty(doc).GetProperty("summary").GetString().Should().Be(expected);
    }

    // ---------------------------------------------------------------- helpers

    private static ImmutableArray<int> ParseFlightList(string flightList) =>
        [.. DigitsRegex.Matches(flightList).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitsRegex { get; }

    // The summary's amount sits between the effect name and the reason: "discretionary DeductPoints 250 — reason".
    [GeneratedRegex(@"discretionary \w+ (?<amount>\d+(?:\.\d+)?) — ")]
    private static partial Regex SummaryAmountRegex { get; }

    private async Task RegisterSixPilotsAsync()
    {
        var slug = Guid.NewGuid().ToString("N")[..8];
        foreach (var i in Enumerable.Range(0, 6))
        {
            var personId = await AuthApi.PostCommandAsync<PersonId>(
                Pete, "/register-person",
                new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = $"pilot-{slug}-{i}@soarscore.test" }, null));
            this.competitors.Add(await AuthApi.PostCommandAsync<CompetitorId>(
                Pete, "/register-competitor", new RegisterCompetitor(this.competitionId, personId)));
        }
    }

    private async Task CreateCompetitionAsync(ClassDefinition definition)
    {
        var contentHash = await AuthApi.PostCommandAsync<string>(Pete, "/publish-class-definition", new PublishClassDefinition(definition));
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await AuthApi.PostCommandAsync<CompetitionId>(
            Pete,
            "/create-competition",
            new CreateCompetition($"Discretionary Penalties {slug}", "Taupo", new DateOnly(2026, 11, 7), new DateOnly(2026, 11, 8), contentHash));
    }

    private async Task FlyAsync(CompetitorId competitorRef, int sequence)
    {
        if (!this.entryIdByCompetitor.TryGetValue(competitorRef, out var entryId))
        {
            entryId = await AuthApi.PostCommandAsync<EntryId>(
                Pete, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, this.groupId, competitorRef));
            this.entryIdByCompetitor[competitorRef] = entryId;
        }

        await AuthApi.PostCommandAsync<EntryId>(Pete, "/open-flight", new OpenFlight(entryId, sequence));
        await AuthApi.PostCommandAsync<EntryId>(
            Pete, "/capture-measurement", new CaptureMeasurement(entryId, sequence, "flightTime", MeasuredValue.Of(FlightTime)));
    }

    /// <summary>Reads every pilot's total and raw score before the penalty, so the Then steps measure the change.</summary>
    private async Task CaptureBaselineAsync()
    {
        var totals = await GetAsync<CompetitionScoreView>($"/competition-result?competitionRef={this.competitionId.Value}");
        var groups = await GetAsync<List<GroupScoreView>>(RoundOneUrl());
        this.baselineTotals = totals.Scores.ToDictionary(s => s.CompetitorRef, s => s.Score);
        this.baselineRaw = groups.SelectMany(g => g.Results).ToDictionary(r => r.CompetitorRef, r => r.PreNormalisationScore);
        this.baselineNormalised = groups.SelectMany(g => g.Results).ToDictionary(r => r.CompetitorRef, r => r.RawScore);
    }

    private async Task RecordDiscretionaryAsync(int pilot, PenaltyEffectSpec effect, TaskRoundCoordinate? taskRound, string? reason)
    {
        await CaptureBaselineAsync();
        this.lastPenalty = (effect.Effect.ToString(), effect.Points, reason);
        this.lastResponse = await AuthApi.PostAsync(
            Pete,
            "/record-discretionary-penalty",
            new RecordDiscretionaryPenalty(
                this.competitionId, this.competitors[pilot - 1], taskRound, effect, reason!, "the contest director"));
    }

    private async Task<decimal> TotalFor(CompetitorId competitorRef)
    {
        var view = await GetAsync<CompetitionScoreView>($"/competition-result?competitionRef={this.competitionId.Value}");
        return view.Scores.Single(s => s.CompetitorRef == competitorRef).Score;
    }

    private async Task<CompetitorTaskResultView> RowFor(CompetitorId competitorRef)
    {
        var groups = await GetAsync<List<GroupScoreView>>(RoundOneUrl());
        return groups.SelectMany(g => g.Results).Single(r => r.CompetitorRef == competitorRef);
    }

    private string RoundOneUrl() =>
        $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1";

    private async Task<JsonDocument> EventLogAsync(bool includePayload)
    {
        var response = await AuthApi.GetAsync(
            Pete,
            new Uri($"/competition-event-log?id={this.competitionId.Value}&includePayload={includePayload}", UriKind.Relative));
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Xunit.TestContext.Current.CancellationToken));
    }

    private static List<JsonElement> PenaltyEvents(JsonDocument doc) =>
        [.. doc.RootElement.GetProperty("streams").EnumerateArray()
            .SelectMany(s => s.GetProperty("events").EnumerateArray())
            .Where(e => string.Equals(e.GetProperty("name").GetString(), "penaltyRecorded", StringComparison.OrdinalIgnoreCase))];

    private static JsonElement LatestPenalty(JsonDocument doc)
    {
        var penalties = PenaltyEvents(doc);
        penalties.Should().NotBeEmpty("the event log holds a penalty entry");
        return penalties[^1];
    }

    private static bool ContainsString(JsonElement element, string value) => element.ValueKind switch
    {
        JsonValueKind.String => string.Equals(element.GetString(), value, StringComparison.Ordinal),
        JsonValueKind.Array => element.EnumerateArray().Any(e => ContainsString(e, value)),
        JsonValueKind.Object => element.EnumerateObject().Any(p => ContainsString(p.Value, value)),
        _ => false,
    };

    // Event payloads write decimals as JSON strings, so the amount may be a number or a string.
    private static bool ContainsNumber(JsonElement element, decimal value) => element.ValueKind switch
    {
        JsonValueKind.Number => element.TryGetDecimal(out var number) && number == value,
        JsonValueKind.String => decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var text) && text == value,
        JsonValueKind.Array => element.EnumerateArray().Any(e => ContainsNumber(e, value)),
        JsonValueKind.Object => element.EnumerateObject().Any(p => ContainsNumber(p.Value, value)),
        _ => false,
    };

    private static async Task<T> GetAsync<T>(string url)
    {
        var response = await AuthApi.GetAsync(Pete, new Uri(url, UriKind.Relative));
        response.EnsureSuccessStatusCode();
        return await AuthApi.ReadAsync<T>(response);
    }
}
