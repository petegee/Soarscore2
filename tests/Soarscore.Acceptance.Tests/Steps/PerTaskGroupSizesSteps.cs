// kanban/completed/per-task-group-sizes.md WI-4 — step definitions for
// Features/PerTaskGroupSizes.feature. Same real-HTTP discipline as
// DrawingACatalogueChoicePhaseSteps.cs: a self-contained [Binding] class with
// its own Given/When/Then phrasing (a step regex shared verbatim across two
// Binding classes is ambiguous to Reqnroll), F3B from the seed corpus
// (20-f3b), one thin scenario.

using System.Globalization;
using System.Net;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.SeedData;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class PerTaskGroupSizesSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private CompetitionId competitionId;
    private HttpResponseMessage? drawResponse;

    [Given(@"^the F3B class is published and adopted by a competition with (\d+) registered competitors$")]
    public async Task GivenTheF3BClassIsPublishedAndAdoptedByACompetitionWithRegisteredCompetitors(int count)
    {
        var definition = Corpus.All.Single(c => c.FileName == "20-f3b").Definition;
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(definition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Per-task Draw {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-pertask-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [When("^the CD draws the preliminary phase with these per-task group sizes$")]
    public async Task WhenTheCdDrawsThePreliminaryPhaseWithThesePerTaskGroupSizes(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var sizes = table.Rows.Select(row =>
            string.IsNullOrWhiteSpace(row["size"])
                ? (int?)null
                : int.Parse(row["size"], CultureInfo.InvariantCulture)).ToList();
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, 1, null, null, sizes));
    }

    [Then("^task A is drawn in two groups of six, task B in groups of three and task C as one group$")]
    public async Task ThenEachTaskRoundIsShapedFromItsOwnSize()
    {
        var view = await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var taskRounds = view.Competition.Phases.Single().Rounds.Single().TaskRounds;

        taskRounds.Select(tr => tr.TaskRef).Should().Equal("A", "B", "C");
        taskRounds[0].Groups.Select(g => g.CompetitorRefs.Length).Order().Should().Equal(6, 6);
        taskRounds[1].Groups.Should().HaveCount(4);
        taskRounds[1].Groups.Should().OnlyContain(g => g.CompetitorRefs.Length >= 2 && g.CompetitorRefs.Length <= 3);
        taskRounds[2].Groups.Select(g => g.CompetitorRefs.Length).Should().Equal(12);
    }

    [When(@"^the CD asks for the preliminary phase to be drawn for (\d+) rounds? with no group sizes$")]
    public async Task WhenTheCdAsksForThePreliminaryPhaseToBeDrawnWithNoGroupSizes(int rounds) =>
        this.drawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));

    [When(@"^the CD asks for the preliminary phase to be drawn for (\d+) rounds? with Duration groups of (\d+)$")]
    public async Task WhenTheCdAsksForThePreliminaryPhaseToBeDrawnWithDurationGroupsOf(int rounds, int size) =>
        this.drawResponse = await ApiClient.PostCommandRawAsync(
            Client, "/draw-phase", new DrawPhase(this.competitionId, rounds, null, null, [.. Enumerable.Range(0, rounds).SelectMany(_ => new int?[] { size, null, null })]));

    [Then("^the draw is accepted with Speed flown as one group of six$")]
    public async Task ThenTheDrawIsAcceptedWithSpeedFlownAsOneGroupOfSix()
    {
        this.drawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "an undersized F3B group warns, it is never refused");
        var view = await CompetitionViewAsync();
        var speed = view.Competition.Phases.Single().Rounds.Single().TaskRounds.Single(tr => tr.TaskRef == "C");
        speed.Groups.Select(g => g.CompetitorRefs.Length).Should().Equal(6);
    }

    [Then("^the drawn phase carries one warning that the field is too small for Speed in round 1$")]
    public async Task ThenTheDrawnPhaseCarriesOneFieldTooSmallWarningForSpeed()
    {
        var view = await CompetitionViewAsync();
        var warnings = view.Competition.Phases.Single().Warnings.Where(w => w.Code == "drawPhase.fieldTooSmall").ToList();
        warnings.Should().ContainSingle();
        warnings[0].Message.Should().StartWith("Round 1, task-round 3 ('C'):");
    }

    [Then("^every round draws Duration as groups of three, three and four$")]
    public async Task ThenEveryRoundDrawsDurationAsGroupsOfThreeThreeAndFour()
    {
        this.drawResponse!.StatusCode.Should().Be(HttpStatusCode.OK, "a requested size under the minimum draws with a warning");
        var view = await CompetitionViewAsync();
        var rounds = view.Competition.Phases.Single().Rounds;
        rounds.Should().HaveCount(2);
        foreach (var round in rounds)
        {
            round.TaskRounds.Single(tr => tr.TaskRef == "A").Groups
                .Select(g => g.CompetitorRefs.Length).Order().Should().Equal(3, 3, 4);
        }
    }

    [Then(@"^the drawn phase carries one below-minimum warning for Duration in each of the (\d+) rounds and none for Distance or Speed$")]
    public async Task ThenTheDrawnPhaseCarriesOneBelowMinimumWarningForDurationInEachRound(int rounds)
    {
        var view = await CompetitionViewAsync();
        var belowMinimum = view.Competition.Phases.Single().Warnings
            .Where(w => w.Code == "drawPhase.groupBelowClassMinimum").Select(w => w.Message).ToList();

        belowMinimum.Should().HaveCount(rounds);
        foreach (var round in Enumerable.Range(1, rounds - 1 + 1))
        {
            var expectedPrefix = $"Round {round}, task-round 1 ('A'):";
            belowMinimum.Should().ContainSingle(m => m.StartsWith(expectedPrefix, StringComparison.Ordinal));
        }
    }

    private async Task<CompetitionView> CompetitionViewAsync() =>
        await ApiClient.GetAsync<CompetitionView>(Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
}
