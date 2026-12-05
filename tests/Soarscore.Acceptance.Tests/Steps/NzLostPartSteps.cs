// Step definitions for Features/NzLostPart.feature, beside the publishing,
// registration and draw steps in CapturingAScoreSteps.cs. Real HTTP against the
// real Soarscore.Api.

using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

public sealed partial class CapturingAScoreSteps
{
    [Given("^the contest director has set up and drawn every round$")]
    public async Task GivenTheContestDirectorHasSetUpAndDrawnEveryRound()
    {
        // Only the values the class leaves for the contest director to choose.
        var choices = new Dictionary<string, decimal>
        {
            ["roundDuration"] = 900m,
            ["contestTime"] = 10800m,
            ["minNewGroup"] = 4m,
        };
        foreach (var parameter in this.classDefinition!.Parameters.Where(p => p.DefaultValue is null))
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/bind-parameter",
                new BindParameter(this.competitionId, parameter.Name, MeasuredValue.Of(choices[parameter.Name]), "The contest director"));
        }

        var phase = this.classDefinition.Phases[0];
        var rounds = phase.Rounds!.MaxRounds!.Value;
        IReadOnlyList<string>? tasks = phase.Rounds.Kind == CompositionKind.ChooseFromCatalogue
            ? [.. phase.Tasks.Take(rounds).Select(t => t.Code)]
            : null;
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, rounds, tasks));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [When(@"^the scorer records that competitor (\d+) flew (\d+) seconds and landed ([\d.]+) metres from the spot in round (\d+)$")]
    public async Task WhenTheScorerRecordsAFlightAndLanding(int competitorOrdinal, decimal seconds, decimal metres, int roundOrdinal)
    {
        var competitorRef = this.competitors[competitorOrdinal - 1];
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var taskRound = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal).TaskRounds.Single();
        var group = taskRound.Groups.Single(g => g.CompetitorRefs.Contains(competitorRef));
        var metrics = this.classDefinition!.Phases[0].Tasks.Single(t => t.Code == taskRound.TaskRef).Metrics;
        var timeMetric = metrics.Any(m => m.Name == "glideTime") ? "glideTime" : "flightTime";

        var entry = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, taskRound.Ordinal, group.Id, competitorRef));
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entry, 1));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entry, 1, timeMetric, MeasuredValue.Of(seconds)));
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entry, 1, "landingDistance", MeasuredValue.Of(metres)));
    }

    [When(@"^the contest director records that competitor (\d+)'s model lost a part in round (\d+)$")]
    public async Task WhenTheContestDirectorRecordsALostPart(int competitorOrdinal, int roundOrdinal)
    {
        var response = await ApiClient.PostCommandRawAsync(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, "lostPart", PenaltyScope.TaskRound, this.competitors[competitorOrdinal - 1],
                new TaskRoundCoordinate(0, roundOrdinal, 1), "the contest director"));

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue($"the class names a lost part as a penalty to record: {body}");
    }

    [Then(@"^competitor (\d+) scores nothing for round (\d+), landing points included$")]
    public async Task ThenCompetitorScoresNothingForRound(int competitorOrdinal, int roundOrdinal)
    {
        var row = await RoundRowAsync(competitorOrdinal, roundOrdinal);

        row.State.Should().Be(TaskResultState.NoResult);
        row.RawScore.Should().Be(0m);
        (await CompetitionTotalAsync(competitorOrdinal)).Should().Be(0m, "no other round has been flown");
    }

    [Then(@"^competitor (\d+) scores (\d+) for round (\d+)$")]
    public async Task ThenCompetitorScoresForRound(int competitorOrdinal, decimal expected, int roundOrdinal)
    {
        var row = await RoundRowAsync(competitorOrdinal, roundOrdinal);

        row.State.Should().Be(TaskResultState.Valid);
        row.RawScore.Should().Be(expected);
        (await CompetitionTotalAsync(competitorOrdinal)).Should().Be(expected, "no other round has been flown");
    }

    private async Task<CompetitorTaskResultView> RoundRowAsync(int competitorOrdinal, int roundOrdinal)
    {
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal={roundOrdinal}&taskRoundOrdinal=1";
        var views = await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
        return views.SelectMany(v => v.Results).Single(r => r.CompetitorRef == this.competitors[competitorOrdinal - 1]);
    }

    private async Task<decimal> CompetitionTotalAsync(int competitorOrdinal)
    {
        var result = await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return result.Scores.Single(s => s.CompetitorRef == this.competitors[competitorOrdinal - 1]).Score;
    }
}
