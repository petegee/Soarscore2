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

    private CompetitionId _competitionId;
    private readonly List<CompetitorId> _competitors = [];
    private readonly Dictionary<CompetitorId, int> _ordinals = [];
    private readonly Dictionary<string, ScoringTeamId> _teamRefs = [];

    private ProtectionGroupId _groupRef;
    private IReadOnlyList<Advisory> _advisories = [];

    // Every press, with the competition stream length before and after it: a
    // no-op must show Before == After, a top-up Before + 1.
    private sealed record Press(ProtectionGroupId GroupRef, IReadOnlyList<Advisory> Advisories, int Before, int After);

    private readonly List<Press> _presses = [];

    private HttpResponseMessage? _refusal;

    // ---------------------------------------------------------------- Given

    [Given(@"^a fresh F5J competition with (\d+) registered competitors$")]
    public async Task GivenAFreshF5JCompetitionWithRegisteredCompetitors(int count)
    {
        var contentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5JDefinition));

        var slug = Guid.NewGuid().ToString("N");
        _competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Protect Team Acceptance {slug}", "Taupo", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 12), contentHash));

        for (var i = 0; i < count; i++)
        {
            var email = $"pilot-protect-{slug}-{i}@example.com".ToLowerInvariant();
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client, "/register-person", new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = email }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(_competitionId, personId));
            _competitors.Add(competitorId);
            _ordinals[competitorId] = i + 1;
        }
    }

    [Given(@"^the scoring team ([A-Za-z]+) holds competitors (.+)$")]
    public async Task GivenTheScoringTeamHoldsCompetitors(string team, string ordinals)
    {
        ArgumentNullException.ThrowIfNull(ordinals);
        var teamRef = await DefineTeamAsync(team);
        foreach (var ordinal in ParseOrdinals(ordinals))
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
            Client, "/withdraw-competitor", new WithdrawCompetitor(_competitionId, Competitor(ordinal)));
    }

    // ----------------------------------------------------------------- When

    [When(@"^the scoring team is protected in the draw$")]
    public async Task WhenTheScoringTeamIsProtectedInTheDraw()
    {
        await ProtectAsync();
    }

    [When(@"^the scoring team is protected again$")]
    public async Task WhenTheScoringTeamIsProtectedAgain()
    {
        await ProtectAsync();
    }

    [When(@"^a protection phase is drawn for (\d+) rounds$")]
    public async Task WhenAProtectionPhaseIsDrawnForRounds(int rounds)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(_competitionId, rounds));
    }

    [When(@"^the protection draw is accepted$")]
    public async Task WhenTheProtectionDrawIsAccepted()
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/accept-draw", new AcceptDraw(_competitionId));
    }

    [When(@"^the scoring team is protected once more$")]
    public async Task WhenTheScoringTeamIsProtectedOnceMore()
    {
        _refusal = await ApiClient.PostCommandRawAsync(
            Client, "/protect-scoring-team", new ProtectScoringTeam(_competitionId, _teamRefs["Kahu"]));
    }

    // ----------------------------------------------------------------- Then

    [Then(@"^the protection group holds competitors (.+)$")]
    public async Task ThenTheProtectionGroupHoldsCompetitors(string ordinals)
    {
        ArgumentNullException.ThrowIfNull(ordinals);
        var expected = ParseOrdinals(ordinals).Select(Competitor).ToArray();
        var view = await RostersAsync();

        var group = view.ProtectionGroups.Single(g => g.GroupRef == _groupRef);
        group.Name.Should().Be("Kahu (team)");
        group.ScoringTeamRef.Should().Be(_teamRefs["Kahu"]);
        group.Members.Should().BeEquivalentTo(expected);
    }

    [Then(@"^the competition read carries the link to the scoring team$")]
    public async Task ThenTheCompetitionReadCarriesTheLinkToTheScoringTeam()
    {
        var response = await Client.GetAsync(new Uri($"/competition?id={_competitionId.Value}", UriKind.RelativeOrAbsolute));
        response.IsSuccessStatusCode.Should().BeTrue();
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        using var document = JsonDocument.Parse(body);
        var groups = document.RootElement.GetProperty("competition").GetProperty("protectionGroups");
        var group = groups.EnumerateArray()
            .Single(g => g.GetProperty("id").GetProperty("value").GetGuid() == _groupRef.Value);

        group.GetProperty("scoringTeamRef").GetProperty("value").GetGuid()
            .Should().Be(_teamRefs["Kahu"].Value);
    }

    [Then(@"^the skipped withdrawal is reported as an advisory naming competitor (\d+)$")]
    public void ThenTheSkippedWithdrawalIsReportedAsAnAdvisoryNamingCompetitor(int ordinal)
    {
        _advisories.Should().ContainSingle();
        var advisory = _advisories[0];
        advisory.Code.Should().Be("protectScoringTeam.memberSkippedWithdrawn");
        advisory.Subjects.Should().ContainSingle();
        advisory.Subjects![0].Kind.Should().Be("competitor");
        advisory.Subjects[0].Id.Should().Be(Competitor(ordinal).Value);
    }

    [Then(@"^the same protection group comes back and the competition is unchanged$")]
    public async Task ThenTheSameProtectionGroupComesBackAndTheCompetitionIsUnchanged()
    {
        _presses.Should().HaveCountGreaterThanOrEqualTo(2);
        var press = _presses[^1];

        press.GroupRef.Should().Be(_presses[0].GroupRef, "a second press must find the linked group, not make another");
        press.After.Should().Be(press.Before, "a no-op press must not append anything");

        var view = await RostersAsync();
        view.ProtectionGroups.Single(g => g.GroupRef == _groupRef).ScoringTeamRef.Should().Be(_teamRefs["Kahu"]);
        (await CompetitionEventCountAsync()).Should().Be(press.After);
    }

    [Then(@"^only competitor (\d+) was added to the protection group$")]
    public async Task ThenOnlyOneCompetitorWasAddedToTheProtectionGroup(int ordinal)
    {
        var press = _presses[^1];
        press.After.Should().Be(press.Before + 1, "a top-up press appends exactly the one missing member");

        var view = await RostersAsync();
        var group = view.ProtectionGroups.Single(g => g.GroupRef == _groupRef);

        group.Members.Should().Contain(Competitor(ordinal));
        group.Members.Should().HaveCount(3);
    }

    [Then(@"^no group holds two members of the scoring team$")]
    public async Task ThenNoGroupHoldsTwoMembersOfTheScoringTeam()
    {
        var matrix = await ApiClient.GetAsync<DrawMatrixView>(
            Client, new Uri($"/draw-matrix?competitionRef={_competitionId.Value}", UriKind.RelativeOrAbsolute));
        var team = _teamRefs["Kahu"];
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

    [Then(@"^the draw diagnostics report no separation violations$")]
    public async Task ThenTheDrawDiagnosticsReportNoSeparationViolations()
    {
        var diagnostics = await ApiClient.GetAsync<DrawProtectionDiagnosticsView>(
            Client, new Uri($"/draw-diagnostics?competitionRef={_competitionId.Value}", UriKind.RelativeOrAbsolute));

        diagnostics.Violations.Should().BeEmpty();
    }

    [Then(@"^the protection is refused because the draw exists$")]
    public async Task ThenTheProtectionIsRefusedBecauseTheDrawExists()
    {
        var before = await CompetitionEventCountAsync();

        _refusal.Should().NotBeNull("the refusal press must have been made");
        _refusal!.StatusCode.Should().Be(System.Net.HttpStatusCode.BadRequest);
        var body = await _refusal.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().Contain("protectScoringTeam.drawExists");

        (await CompetitionEventCountAsync()).Should().Be(before);
    }

    [Then(@"^the openapi document publishes the protect-scoring-team command$")]
    public static async Task ThenTheOpenApiDocumentPublishesTheProtectScoringTeamCommand()
    {
        var response = await Client.GetAsync(new Uri("/openapi/v1.json", UriKind.RelativeOrAbsolute));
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
        if (_teamRefs.TryGetValue(name, out var existing))
        {
            return existing;
        }

        var teamRef = await ApiClient.PostCommandAsync<ScoringTeamId>(
            Client, "/define-scoring-team", new DefineScoringTeam(_competitionId, name));
        _teamRefs[name] = teamRef;
        return teamRef;
    }

    private async Task AssignAsync(ScoringTeamId teamRef, int ordinal)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/assign-scoring-team-membership",
            new AssignScoringTeamMembership(_competitionId, Competitor(ordinal), teamRef, true));
    }

    private async Task ProtectAsync()
    {
        var before = await CompetitionEventCountAsync();

        var (value, warnings) = await ApiClient.PostCommandWithWarningsAsync<ProtectionGroupId>(
            Client, "/protect-scoring-team", new ProtectScoringTeam(_competitionId, _teamRefs["Kahu"]));

        _groupRef = value;
        _advisories = warnings;
        var after = await CompetitionEventCountAsync();
        _presses.Add(new Press(value, warnings, before, after));
    }

    private async Task<TeamRostersView> RostersAsync() =>
        await ApiClient.GetAsync<TeamRostersView>(
            Client, new Uri($"/competition-teams?competitionRef={_competitionId.Value}", UriKind.RelativeOrAbsolute));

    private async Task<int> CompetitionEventCountAsync()
    {
        var log = await ApiClient.GetAsync<CompetitionEventLogView>(
            Client, new Uri($"/competition-event-log?id={_competitionId.Value}", UriKind.RelativeOrAbsolute));
        return log.Streams.Single(s => s.Kind == "competition").Events.Length;
    }

    private CompetitorId Competitor(int ordinal) => _competitors[ordinal - 1];

    private static int[] ParseOrdinals(string ordinals) =>
        ordinals.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToArray();
}
