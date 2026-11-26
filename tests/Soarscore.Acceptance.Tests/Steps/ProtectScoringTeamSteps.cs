// kanban/completed/ui_protect-scoring-team.md WI-6 — the end-to-end proof
// that protecting a scoring team keeps its live members apart in the draw and
// tops up as the team grows.
//
// A self-contained [Binding] class with its own step phrasings, because
// Reqnroll binds regexes assembly-wide and a shared regex across two classes
// is an ambiguous match (the ScoringTeamsSteps header says so). Every step
// drives real HTTP against the real Soarscore.Api.
//
// F5J (30-f5j) with 19 registered competitors: one withdraws, so 18 are live
// and MinPerGroup 6 draws them to exactly three groups of six — enough groups
// to keep the three mutually protected team members apart.

using System.Text.Json;
using AwesomeAssertions;
using Reqnroll;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Acceptance.Tests.Steps;

[Binding]
public sealed class ProtectScoringTeamSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    private static readonly ClassDefinition F5JDefinition = Corpus.All.Single(c => c.FileName == "30-f5j").Definition;

    private CompetitionId competitionId;
    private readonly List<CompetitorId> competitors = [];
    private readonly Dictionary<string, ScoringTeamId> teamRefs = [];

    private ProtectionGroupId groupRef;
    private IReadOnlyList<Advisory> advisories = [];

    // Every press, with the competition stream length before and after it: a
    // no-op must show Before == After, a top-up Before + 1.
    private sealed record Press(ProtectionGroupId GroupRef, IReadOnlyList<Advisory> Advisories, int Before, int After);

    private readonly List<Press> presses = [];

    private HttpResponseMessage? refusal;

    // The competition stream length captured before the refused press, so the
    // Then step can prove the refusal changed nothing (A1).
    private int refusalBefore;

    // ---------------------------------------------------------------- Given

    [Given(@"^a fresh F5J competition with (\d+) registered competitors$")]
    public async Task GivenAFreshF5JCompetitionWithRegisteredCompetitors(int count)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        var slug = Guid.NewGuid().ToString("N");
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Protect Team Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        foreach (var i in Enumerable.Range(0, count))
        {
            var email = $"pilot-protect-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }
    }

    [Given("^the scoring team ([A-Za-z]+) holds competitors (.+)$")]
    public async Task GivenTheScoringTeamHoldsCompetitors(string team, string ordinalList)
    {
        ArgumentNullException.ThrowIfNull(ordinalList);
        var teamRef = await DefineTeamAsync(team);
        foreach (var ordinal in ParseOrdinals(ordinalList))
        {
            await AssignAsync(teamRef, ordinal);
        }
    }

    [Given(@"^competitor (\d+) joins the scoring team ([A-Za-z]+)$")]
    public async Task GivenCompetitorJoinsTheScoringTeam(int ordinal, string team)
    {
        await AssignAsync(await DefineTeamAsync(team), ordinal);
    }

    [When(@"^competitor (\d+) now joins the scoring team ([A-Za-z]+)$")]
    public async Task WhenCompetitorNowJoinsTheScoringTeam(int ordinal, string team)
    {
        await AssignAsync(await DefineTeamAsync(team), ordinal);
    }

    [Given(@"^competitor (\d+) withdraws before the draw$")]
    public async Task GivenCompetitorWithdrawsBeforeTheDraw(int ordinal)
    {
        await ApiClient.PostCommandAsync<CompetitorId>(
            Client, "/withdraw-competitor", new WithdrawCompetitor(this.competitionId, Competitor(ordinal)));
    }

    // ----------------------------------------------------------------- When

    [When("^the scoring team is protected in the draw$")]
    public async Task WhenTheScoringTeamIsProtectedInTheDraw()
    {
        await ProtectAsync();
    }

    [When("^the scoring team is protected again$")]
    public async Task WhenTheScoringTeamIsProtectedAgain()
    {
        await ProtectAsync();
    }

    [When(@"^a protection phase is drawn for (\d+) rounds$")]
    public async Task WhenAProtectionPhaseIsDrawnForRounds(int rounds)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
    }

    [When("^the protection draw is accepted$")]
    public async Task WhenTheProtectionDrawIsAccepted()
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [When("^the scoring team is protected once more$")]
    public async Task WhenTheScoringTeamIsProtectedOnceMore()
    {
        this.refusalBefore = await CompetitionEventCountAsync();
        this.refusal = await ApiClient.PostCommandRawAsync(
            Client, "/protect-scoring-team", new ProtectScoringTeam(this.competitionId, this.teamRefs["Kahu"]));
    }

    // ----------------------------------------------------------------- Then

    [Then("^the protection group holds competitors (.+)$")]
    public async Task ThenTheProtectionGroupHoldsCompetitors(string ordinalList)
    {
        ArgumentNullException.ThrowIfNull(ordinalList);
        var expected = ParseOrdinals(ordinalList).Select(Competitor).ToArray();
        var view = await RostersAsync();

        var group = view.ProtectionGroups.Single(g => g.GroupRef == this.groupRef);
        group.Name.Should().Be("Kahu (team)");
        group.ScoringTeamRef.Should().Be(this.teamRefs["Kahu"]);
        group.Members.Should().BeEquivalentTo(expected);
    }

    [Then("^the competition read carries the link to the scoring team$")]
    public async Task ThenTheCompetitionReadCarriesTheLinkToTheScoringTeam()
    {
        var response = await Client.GetAsync(new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue();
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(body);
        var groups = document.RootElement.GetProperty("competition").GetProperty("protectionGroups");
        var group = groups.EnumerateArray()
            .Single(g => g.GetProperty("id").GetProperty("value").GetGuid() == this.groupRef.Value);

        group.GetProperty("scoringTeamRef").GetProperty("value").GetGuid()
            .Should().Be(this.teamRefs["Kahu"].Value);
    }

    [Then(@"^the skipped withdrawal is reported as an advisory naming competitor (\d+)$")]
    public void ThenTheSkippedWithdrawalIsReportedAsAnAdvisoryNamingCompetitor(int ordinal)
    {
        this.advisories.Should().ContainSingle();
        var advisory = this.advisories[0];
        advisory.Code.Should().Be("protectScoringTeam.memberSkippedWithdrawn");
        advisory.Subjects.Should().ContainSingle();
        advisory.Subjects![0].Kind.Should().Be("competitor");
        advisory.Subjects[0].Id.Should().Be(Competitor(ordinal).Value);
    }

    [Then("^the same protection group comes back and the competition is unchanged$")]
    public async Task ThenTheSameProtectionGroupComesBackAndTheCompetitionIsUnchanged()
    {
        this.presses.Should().HaveCountGreaterThanOrEqualTo(2);
        var press = this.presses[^1];

        press.GroupRef.Should().Be(this.presses[0].GroupRef, "a second press must find the linked group, not make another");
        press.After.Should().Be(press.Before, "a no-op press must not append anything");

        var view = await RostersAsync();
        view.ProtectionGroups.Single(g => g.GroupRef == this.groupRef).ScoringTeamRef.Should().Be(this.teamRefs["Kahu"]);
        (await CompetitionEventCountAsync()).Should().Be(press.After);
    }

    [Then(@"^only competitor (\d+) was added to the protection group$")]
    public async Task ThenOnlyOneCompetitorWasAddedToTheProtectionGroup(int ordinal)
    {
        var press = this.presses[^1];
        press.After.Should().Be(press.Before + 1, "a top-up press appends exactly the one missing member");

        var view = await RostersAsync();
        var group = view.ProtectionGroups.Single(g => g.GroupRef == this.groupRef);

        group.Members.Should().Contain(Competitor(ordinal));
        group.Members.Should().HaveCount(3);
    }

    [Then("^no group holds two members of the scoring team$")]
    public async Task ThenNoGroupHoldsTwoMembersOfTheScoringTeam()
    {
        var matrix = await ApiClient.GetAsync<DrawMatrixView>(
            Client, new Uri($"/draw-matrix?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var team = this.teamRefs["Kahu"];
        var members = (await RostersAsync()).ScoringTeams.Single(t => t.TeamRef == team)
            .Members.Select(m => m.CompetitorRef)
            .ToHashSet();

        matrix.Groups.Should().NotBeEmpty();
        foreach (var group in matrix.Groups)
        {
            var inGroup = group.CompetitorRefs.Count(id => members.Contains(id));
            inGroup.Should().BeLessThanOrEqualTo(1, $"group {group.GroupOrdinal} in round {group.RoundOrdinal} held two team members");
        }
    }

    [Then("^the draw diagnostics report no separation violations$")]
    public async Task ThenTheDrawDiagnosticsReportNoSeparationViolations()
    {
        var diagnostics = await ApiClient.GetAsync<DrawProtectionDiagnosticsView>(
            Client, new Uri($"/draw-diagnostics?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        diagnostics.Violations.Should().BeEmpty();
    }

    [Then("^the protection is refused because the draw exists$")]
    public async Task ThenTheProtectionIsRefusedBecauseTheDrawExists()
    {
        this.refusal.Should().NotBeNull("the refusal press must have been made");
        this.refusal!.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await this.refusal.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().Contain("protectScoringTeam.drawExists");

        // before was captured by the When step, before the refused POST: a real
        // check that the refusal appended nothing (A1).
        (await CompetitionEventCountAsync()).Should().Be(this.refusalBefore);
    }

    [Then("^the openapi document publishes the protect-scoring-team command$")]
    public static async Task ThenTheOpenApiDocumentPublishesTheProtectScoringTeamCommand()
    {
        var response = await Client.GetAsync(new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute), TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.Should().BeTrue("the in-box OpenAPI document must serve");
        var document = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        document.Should().Contain("\"/protect-scoring-team\"");
        document.Should().Contain("\"Advisory\"",
            "the advisory schema component is renamed from DrawWarning — the UI's generated types must follow");
        document.Should().NotContain("\"DrawWarning\"");
    }

    // -------------------------------------------------------------- helpers

    private async Task<ScoringTeamId> DefineTeamAsync(string name)
    {
        if (this.teamRefs.TryGetValue(name, out var existing))
        {
            return existing;
        }

        var teamRef = await ApiClient.PostCommandAsync<ScoringTeamId>(
            Client, "/define-scoring-team", new DefineScoringTeam(this.competitionId, name));
        this.teamRefs[name] = teamRef;
        return teamRef;
    }

    private async Task AssignAsync(ScoringTeamId teamRef, int ordinal)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/assign-scoring-team-membership",
            new AssignScoringTeamMembership(this.competitionId, Competitor(ordinal), teamRef, true));
    }

    private async Task ProtectAsync()
    {
        var before = await CompetitionEventCountAsync();

        var (value, warnings) = await ApiClient.PostCommandWithWarningsAsync<ProtectionGroupId>(
            Client, "/protect-scoring-team", new ProtectScoringTeam(this.competitionId, this.teamRefs["Kahu"]));

        this.groupRef = value;
        this.advisories = warnings;
        var after = await CompetitionEventCountAsync();
        this.presses.Add(new Press(value, warnings, before, after));
    }

    private async Task<TeamRostersView> RostersAsync() =>
        await ApiClient.GetAsync<TeamRostersView>(
            Client, new Uri($"/competition-teams?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private async Task<int> CompetitionEventCountAsync()
    {
        var log = await ApiClient.GetAsync<CompetitionEventLogView>(
            Client, new Uri($"/competition-event-log?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        return log.Streams.Single(s => s.Kind == "competition").Events.Length;
    }

    private CompetitorId Competitor(int ordinal) => this.competitors[ordinal - 1];

    private static int[] ParseOrdinals(string ordinals) =>
        [.. ordinals.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(int.Parse)];
}
