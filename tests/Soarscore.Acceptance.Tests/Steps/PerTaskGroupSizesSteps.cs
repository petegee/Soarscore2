// kanban/completed/per-task-group-sizes.md WI-4 — step definitions for
// Features/PerTaskGroupSizes.feature. Same real-HTTP discipline as
// DrawingACatalogueChoicePhaseSteps.cs: a self-contained [Binding] class with
// its own Given/When/Then phrasing (a step regex shared verbatim across two
// Binding classes is ambiguous to Reqnroll), F3B from the seed corpus
// (20-f3b), one thin scenario.

using System.Globalization;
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

        for (var i = 0; i < count; i++)
        {
            var email = $"pilot-pertask-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
        }
    }

    [When(@"^the CD draws the preliminary phase with these per-task group sizes$")]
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

    [Then(@"^task A is drawn in two groups of six, task B in groups of three and task C as one group$")]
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
}
