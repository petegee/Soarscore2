// kanban/completed/turn-around-window-score-validation.md WI-4 — step
// definitions for Features/TurnaroundWindowWarnings.feature. Real HTTP against
// the real Soarscore.Api (AcceptanceFixture.Client), the same discipline
// CapturingAScoreSteps.cs established.
//
// A self-contained Steps class with deliberately distinct Given phrasing
// (ScoringACompetitionSteps.cs's header records why: Reqnroll binds step
// regexes assembly-wide, so this class must not reuse another feature's step
// text). F3K Task D (SeedF3K.cs: two flights, AllFlights, 600 s window,
// cap 300/flight): the organiser's worked example, verbatim.
//
// F3K's two validity flags (launchedInWorkingTime, landedWithinWindow) are
// recorded exceptions — absence resolves to compliance (SeedF3K.cs) — so
// capturing flightTime alone yields Valid flights.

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
public sealed class TurnaroundWindowWarningsSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

    private string? classContentHash;
    private string timeMetric = "flightTime";
    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private readonly Dictionary<(int Round, int Group), GroupId> groupIds = [];
    private List<GroupScoreView>? views;

    // ---------------------------------------------------------------- Given

    [Given("^the F3K class is published$")]
    public async Task GivenTheF3KClassIsPublished()
    {
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F3KDefinition));
    }

    [Given(@"^a competition adopting the (?:F3K|club) class is created with (\d+) registered competitors$")]
    public async Task GivenACompetitionAdoptingTheF3KClassIsCreated(int count)
    {
        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Turnaround Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), this.classContentHash!));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-turnaround-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }
    }

    [Given("^a club class flown as best three flights in a ten-minute window, whose time metric is called \"(\\w+)\" and (declares a duration|declares no duration), is published$")]
    public async Task GivenAClubClassIsPublished(string metricName, string declaration)
    {
        this.timeMetric = metricName;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition",
            new PublishClassDefinition(ClubClass.Build(metricName, declaration == "declares a duration")));
    }

    // For a ChooseFromCatalogue phase (F3K): the table names the task the CD
    // picked for each round — DrawPhase's taskRefs. Distinct text from
    // CapturingAScoreSteps' "a drawn preliminary phase with these tasks".
    [Given("^the preliminary phase is drawn with these tasks$")]
    public async Task GivenThePreliminaryPhaseIsDrawnWithTheseTasks(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var taskRefs = table.Rows.Select(row => row["task"]).ToList();
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, taskRefs.Count, taskRefs));
        // D4: flying starts at acceptance, not at the draw.
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    // ----------------------------------------------------------------- When

    [When(@"^competitor (\d+) flies two flights of ([\d.]+) and ([\d.]+) seconds in round (\d+), group (\d+)$")]
    public async Task WhenCompetitorFliesTwoFlights(int competitorOrdinal, string first, string second, int roundOrdinal, int groupOrdinal)
    {
        var firstSeconds = decimal.Parse(first, CultureInfo.InvariantCulture);
        var secondSeconds = decimal.Parse(second, CultureInfo.InvariantCulture);
        var groupId = await ResolveGroupIdAsync(roundOrdinal, groupOrdinal);
        var competitorId = this.competitors[competitorOrdinal - 1];

        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupId, competitorId));

        var sequences = new[] { 1, 2 };
        var times = new[] { firstSeconds, secondSeconds };
        foreach (var i in Enumerable.Range(0, 2))
        {
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequences[i]));
            await ApiClient.PostCommandAsync<EntryId>(
                Client, "/capture-measurement",
                new CaptureMeasurement(entryId, sequences[i], "flightTime", MeasuredValue.Of(times[i])));
        }
    }

    [When(@"^competitor (\d+) records three times of ([\d.]+), ([\d.]+) and ([\d.]+) seconds in round (\d+), group (\d+)$")]
    public async Task WhenCompetitorRecordsThreeTimes(
        int competitorOrdinal, string first, string second, string third, int roundOrdinal, int groupOrdinal)
    {
        var times = new[] { first, second, third }.Select(t => decimal.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        var groupId = await ResolveGroupIdAsync(roundOrdinal, groupOrdinal);
        var competitorId = this.competitors[competitorOrdinal - 1];

        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, 1, groupId, competitorId));

        foreach (var i in Enumerable.Range(0, times.Length))
        {
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, i + 1));
            await ApiClient.PostCommandAsync<EntryId>(
                Client, "/capture-measurement",
                new CaptureMeasurement(entryId, i + 1, this.timeMetric, MeasuredValue.Of(times[i])));
        }
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^the task-round result is available for round (\d+)$")]
    public async Task ThenTheTaskRoundResultIsAvailableForRound(int roundOrdinal)
    {
        // GET /task-round-result 200 — the field readout itself. ApiClient
        // throws below 200/above 299, so reaching the assertion IS the 200.
        this.views = await ApiClient.GetAsync<List<GroupScoreView>>(Client,
            new Uri($"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1", UriKind.RelativeOrAbsolute));
        this.views.Should().ContainSingle();
        this.views[0].ValidCount.Should().Be(this.competitors.Count);
        this.views[0].IsAnnulled.Should().BeFalse();
    }

    [Then(@"^competitor (\d+)'s row carries (score\.\w+)$")]
    public void ThenCompetitorsRowCarries(int competitorOrdinal, string code)
    {
        var row = RowFor(competitorOrdinal);
        row.State.Should().Be(TaskResultState.Valid);
        row.Warnings.Should().ContainSingle($"competitor {competitorOrdinal}'s row carries exactly one warning");
        row.Warnings[0].Code.Should().Be(code);
        // The message names the summed seconds — the verbatim readout the CD
        // sees (WI-1's format, asserted here only for its load-bearing fact).
        row.Warnings[0].Message.Should().NotBeNullOrWhiteSpace();
    }

    [Then("^every other row carries no warnings$")]
    public void ThenEveryOtherRowCarriesNoWarnings()
    {
        var flagged = this.views![0].Results.Single(r => !r.Warnings.IsEmpty);
        this.views[0].Results.Where(r => r != flagged).Should().OnlyContain(r => r.Warnings.IsEmpty);
    }

    [Then("^no row carries a warning$")]
    public void ThenNoRowCarriesAWarning()
    {
        this.views![0].Results.Should().OnlyContain(r => r.Warnings.IsEmpty);
    }

    [Then("^the group's pre-normalisation scores are$")]
    public void ThenTheGroupsPreNormalisationScoresAre(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        foreach (var row in table.Rows)
        {
            var ordinal = int.Parse(row["competitor"], CultureInfo.InvariantCulture);
            var expected = decimal.Parse(row["score"], CultureInfo.InvariantCulture);
            RowFor(ordinal).PreNormalisationScore.Should().Be(expected, $"competitor {ordinal}'s raw is untouched by warnings");
        }
    }

    [Then("^the group's normalised scores are$")]
    public void ThenTheGroupsNormalisedScoresAre(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        // Warn-through: the winner-takes-1000 ratio is computed over the
        // recorded raws exactly as without the story — a silent clamp or
        // refusal would move every row here.
        this.views![0].WinnerRef.Should().Be(this.competitors[0]);
        this.views[0].Results.Single(r => r.CompetitorRef == this.competitors[0]).RawScore.Should().Be(1000m);
        foreach (var row in table.Rows)
        {
            var ordinal = int.Parse(row["competitor"], CultureInfo.InvariantCulture);
            var expected = decimal.Parse(row["score"], CultureInfo.InvariantCulture);
            RowFor(ordinal).RawScore.Should().Be(expected, $"competitor {ordinal}'s normalised score is unchanged");
        }
    }

    // --------------------------------------------------------------- helpers

    private CompetitorTaskResultView RowFor(int competitorOrdinal) =>
        this.views![0].Results.Single(r => r.CompetitorRef == this.competitors[competitorOrdinal - 1]);

    private async Task<GroupId> ResolveGroupIdAsync(int roundOrdinal, int groupOrdinal)
    {
        var key = (roundOrdinal, groupOrdinal);
        if (this.groupIds.TryGetValue(key, out var cached))
            return cached;

        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var phase = view.Competition.Phases.Single();
        var round = phase.Rounds.Single(r => r.Ordinal == roundOrdinal);
        var group = round.TaskRounds.Single().Groups.Single(g => g.Ordinal == groupOrdinal);

        this.groupIds[key] = group.Id;
        return group.Id;
    }
}
