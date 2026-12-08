// kanban/completed/rem_penalty-exclusion-is-per-entry-not-per-attempt.md WI-9 — step
// definitions for Features/PenaltiesPerAttempt.feature. Every step drives real HTTP
// against the real Soarscore.Api (AcceptanceFixture.Client), the same discipline
// ScoringACompetitionSteps.cs established.
//
// The scenarios fly each class's all-flights task (both seeds' Task C: F3K's
// "All up, last down" and F5K's "All up, 4 minutes maximum (3x)" — three launches,
// every attempt summed), so a penalty on any attempt lands on the entry's raw and
// the per-attempt exclusion/accrual is observable through the task-round result.
// Flight times stay below each task's per-flight cap (F3K 180, F5K 240) for the
// 170 s fixtures, so raw == the sum of flight times exactly, and every expected
// value below is computed from that one fact. The penalty-cap fixture flies
// 400 s per flight (Finding 2 of rem_f3f-penalty-cap-exceeds-1000.md): raw
// 3 × 400 = 1200 keeps its 1000/1100-point deductions observable below the
// C.19 zero-score floor, while the per-attempt feature's scenarios keep 170 s.
// The unpenalised baseline per competitor is recorded at capture
// time; the Then steps assert the penalty's exact arithmetic against it.
//
// F5K's MinPerGroup is a CD-decided parameter with no default (SeedF5K.cs),
// so its draw refuses until the parameter is bound — the draw step binds it. And
// the F5K seed declares no launch-height penalty (the NLH bands are a scoring
// term), so the fixture adds one: launchHeightExceeded, 50 points per occurrence,
// no exclusion group — PerOccurrence across all flights sums occurrences (story
// invariant 2), which is exactly what the scenario pins.

using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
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
public sealed partial class PenaltiesPerAttemptSteps
{
    private static HttpClient Client => AcceptanceFixture.Client;

    // F3K seed — safetyAreaObjectContact (100) and safetyAreaPersonContact (300),
    // both OncePerAttempt and joined by the safetyInfraction exclusion group
    // (SeedF3K.cs Excluded). PermittedScopes null ⇒ any scope, which is what the
    // dual-scope scenario's own fixture relies on too.
    private static readonly ClassDefinition F3KDefinition = Corpus.All.Single(c => c.FileName == "10-f3k").Definition;

    private static readonly ClassDefinition F3BDefinition = Corpus.All.Single(c => c.FileName == "20-f3b").Definition;

    private static readonly ClassDefinition F5KDefinition = Corpus.All.Single(c => c.FileName == "40-f5k").Definition;

    private static readonly PenaltyDefinition LaunchHeightPerOccurrence = new()
    {
        InfractionType = "launchHeightExceeded",
        Accrual = PenaltyAccrual.PerOccurrence,
        Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 50m)],
    };

    private static readonly ClassDefinition F5KWithLaunchHeight = F5KDefinition with
    {
        Name = "RC Electric Thermal Duration, Multiple-Task (acceptance fixture: launchHeightExceeded)",
        Version = "FAI F5 Electric 2026 ed.2 + acceptance launchHeightExceeded",
        Penalties = [.. F5KDefinition.Penalties, LaunchHeightPerOccurrence],
    };

    private static readonly PenaltyDefinition DualScope = new()
    {
        InfractionType = "dualScope",
        Accrual = PenaltyAccrual.OncePerAttempt,
        PermittedScopes = [PenaltyScope.Flight, PenaltyScope.Entry],
        Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 150m)],
    };

    private static readonly ClassDefinition F3KWithDualScope = F3KDefinition with
    {
        Name = "RC Hand-Launch Gliders (acceptance fixture: dualScope penalty)",
        Version = "FAI F3 Soaring 2025 ed.2 + acceptance dualScope",
        Penalties = [.. F3KDefinition.Penalties, DualScope],
    };

    // F3F.1.10 shapes (kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md):
    // crossing PerOccurrence 100 with the 1000-point MaxDeduction cap, person
    // contact 1000, object contact 100 — two exclusion groups exactly as the F3F
    // seed declares them, flown on the F3K corpus's all-flights task so a
    // per-attempt penalty is observable through the task-round result. The
    // fixture's Task C drops F3K's own 180 s per-flight cap (F3K.11.3, TaskC in
    // SeedF3K.cs): with it, a 400 s flight scores 180 and the raw (540) sits
    // below the deductions, so the C.19 zero-score floor swallows them and the
    // cap is unobservable (story Finding 2). Capless, raw == the sum of flight
    // times — 3 × 400 s = 1200 — and the deductions stay observable below the
    // floor (capped 1200 − 1000 = 200 vs uncapped 1200 − 1100 = 100).
    private static readonly ClassDefinition F3KWithF3FCappedSafety = F3KDefinition with
    {
        Name = "RC Hand-Launch Gliders (acceptance fixture: F3F-shaped capped safety penalties)",
        Version = "FAI F3 Soaring 2025 ed.2 + acceptance f3f-cap",
        Phases = [.. F3KDefinition.Phases.Select(p =>
            p with
            {
                Tasks = [.. p.Tasks.Select(t =>
                    t.Code == "C"
                        ? t with { Score = [SeedData.ScoreTerm.Rate("flightTime", 1)] }  // no per-flight cap — see above
                        : t)],
            })],
        Penalties =
        [
            new PenaltyDefinition
            {
                InfractionType = "safetyPlaneCrossing",
                ExclusionGroups = ["safetyMax"],
                Accrual = PenaltyAccrual.PerOccurrence,
                MaxDeduction = 1000m,                                   // F3F.1.10 "only 1000 points will be deducted"
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
            },
            new PenaltyDefinition
            {
                InfractionType = "safetyAreaObjectContact",
                ExclusionGroups = ["contact"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 100m)],
            },
            new PenaltyDefinition
            {
                InfractionType = "safetyAreaPersonContact",
                ExclusionGroups = ["contact", "safetyMax"],
                Effects = [new PenaltyEffectSpec(PenaltyEffect.DeductPoints, 1000m)],
            },
        ],
    };

    private string? classContentHash;
    private bool publishedClassIsF5K;

    // The fixture's flight time, per class fixture: the per-attempt feature's
    // scenarios fly 170 s (below every task's per-flight cap, so raw == the sum
    // of flight times exactly); the penalty-cap fixture flies 400 s so its
    // deduction (1000/1100) stays observable below the C.19 zero-score floor
    // (kanban/completed/rem_f3f-penalty-cap-exceeds-1000.md Finding 2).
    private decimal fixtureFlightTime = 170m;

    private CompetitionId competitionId;
    private List<CompetitorId> competitors = [];
    private GroupId groupId;

    // competitorRef → (flight sequence → captured flight time) and the entry's
    // unpenalised baseline, recorded by the flying Givens so the Then steps
    // compute the expected deduction from the same fact the Given recorded.
    private readonly Dictionary<CompetitorId, EntryId> entryIdByCompetitor = [];
    private readonly Dictionary<CompetitorId, Dictionary<int, decimal>> flightTimesByCompetitor = [];
    private readonly Dictionary<CompetitorId, decimal> entryBaselineByCompetitor = [];

    private EntryId? originalEntryId;
    private GroupId reflightGroupId;
    private EntryId? reflightEntryId;

    private HttpResponseMessage? lastResponse;

    // ---------------------------------------------------------------- Given: class & competition

    [Given("^the F3K class definition is published$")]
    public async Task GivenTheF3KClassDefinitionIsPublished()
    {
        this.fixtureFlightTime = 170m;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F3KDefinition));
        this.publishedClassIsF5K = false;
    }

    [Given(@"^a published F5K class declaring a PerOccurrence launch-height penalty of (\d+) points per occurrence$")]
    public async Task GivenAPublishedF5KClassDeclaringAPerOccurrenceLaunchHeightPenalty(decimal points)
    {
        points.Should().Be(50m, "the launch-height scenario's arithmetic (3 occurrences × 50 = 150) assumes this amount");
        this.fixtureFlightTime = 170m;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F5KWithLaunchHeight));
        this.publishedClassIsF5K = true;
    }

    [Given(@"^a published class declaring a dual-scope penalty ""dualScope"" \(Flight and Entry, OncePerAttempt, (\d+) pts\)$")]
    public async Task GivenAPublishedClassDeclaringADualScopePenalty(decimal points)
    {
        points.Should().Be(150m, "the dual-scope scenario's arithmetic (3 × 150 = 450) assumes this amount");
        this.fixtureFlightTime = 170m;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F3KWithDualScope));
        this.publishedClassIsF5K = false;
    }

    [Given("^a published class declaring F3F-shaped safety penalties with a 1000-point crossing cap$")]
    public async Task GivenAPublishedClassDeclaringF3FShapedSafetyPenaltiesWithACrossingCap()
    {
        // 400 s per flight: raw 3 × 400 = 1200 keeps the 1000/1100-point
        // deductions observable below the C.19 zero-score floor — with 170 s
        // (raw 510) both deductions floor the score to 0 and the cap is
        // unobservable (story Finding 2). The other fixtures fly 170 s.
        this.fixtureFlightTime = 400m;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F3KWithF3FCappedSafety));
        this.publishedClassIsF5K = false;
    }

    [Given(@"^a competition is created adopting the class, with (\d+) registered competitors$")]
    public async Task GivenACompetitionIsCreatedAdoptingItWithRegisteredCompetitors(int count)
    {
        // A unique slug per call — the F5K and dual-scope scenarios re-run this
        // step after the Background already created one competition. Fresh
        // scenario state each time: a new competition is a new field.
        var slug = Guid.NewGuid().ToString("N")[..8];
        this.competitionId = await ApiClient.PostCommandAsync<CompetitionId>(
            Client,
            "/create-competition",
            new CreateCompetition($"Penalties Per Attempt {slug}", "Taupo", new DateOnly(2026, 10, 27), new DateOnly(2026, 10, 28), this.classContentHash!));

        this.competitors = [];
        this.entryIdByCompetitor.Clear();
        this.flightTimesByCompetitor.Clear();
        this.entryBaselineByCompetitor.Clear();
        this.originalEntryId = null;
        this.reflightGroupId = default;
        this.reflightEntryId = null;

        foreach (var i in Enumerable.Range(0, count))
        {
            var personId = await ApiClient.PostCommandAsync<PersonId>(
                Client,
                "/register-person",
                new RegisterPerson($"Pilot {i + 1}", new ContactDetails { Email = $"pilot-{slug}-{i}@soarscore.test" }, null));
            var competitorId = await ApiClient.PostCommandAsync<CompetitorId>(
                Client, "/register-competitor", new RegisterCompetitor(this.competitionId, personId));
            this.competitors.Add(competitorId);
        }

        this.competitors.Should().HaveCount(count);
    }

    [Given("^the preliminary phase is drawn for a single round$")]
    public async Task GivenThePreliminaryPhaseIsDrawnForASingleRound()
    {
        // F5K's MinPerGroup is a CD-decided parameter with no default
        // (SeedF5K.cs) — the draw refuses until it is bound, so the draw step
        // binds it where the organiser would. Six is what makes a 6-pilot field
        // draw to exactly one group.
        if (this.publishedClassIsF5K)
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client,
                "/bind-parameter",
                new BindParameter(this.competitionId, "minPerGroup", MeasuredValue.Of(6m), "the contest director"));
        }

        // Both classes here are catalogue-choice phases: the CD names the task
        // for the round as part of the draw itself (DrawingACatalogueChoicePhase
        // precedent). Task C — the three-launch all-flights task in both seeds.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, 1, ["C"]));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given(@"^round (\d+)'s draw holds all (\d+) competitors in a single group$")]
    public async Task GivenRoundsDrawHoldsAllCompetitorsInASingleGroup(int roundOrdinal, int count)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);
        round.TaskRounds.Should().ContainSingle();
        round.TaskRounds.Single().Groups.Should().ContainSingle();
        this.groupId = round.TaskRounds.Single().Groups.Single().Id;
        round.TaskRounds.Single().Groups.Single().CompetitorRefs.Should().HaveCount(count);
    }

    // ---------------------------------------------------------------- Given: flying

    [Given(@"^competitor (\d+) has flown (?:only )?flights? ([\d, and ]+) in the round$")]
    public async Task GivenCompetitorHasFlownFlightsInTheRound(int competitorNumber, string flightList)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        foreach (var sequence in ParseFlightList(flightList))
        {
            await FlyAsync(competitorRef, sequence);
        }
    }

    [Given(@"^competitor (\d+)'s original entry has flown flight (\d+)$")]
    public async Task GivenCompetitorsOriginalEntryHasFlownFlight(int competitorNumber, int sequence)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        var entryId = await FlyAsync(competitorRef, sequence);
        this.originalEntryId = entryId;
    }

    [Given(@"^a reflight is granted for competitor (\d+)$")]
    public async Task GivenAReflightIsGrantedForCompetitor(int competitorNumber)
    {
        // F3K's reflight rule needs a new group of at least four (F3K.9.6
        // MinNewGroupSize 4): the entitled pilot plus three fillers drawn from
        // the same task-round's field. Appending the group and opening the
        // entitled pilot's entry into it is what "a reflight is granted" means
        // here — the CD's allocation is the act (reflight-aggregate-destination
        // D5), and the entitled entry is the re-flyer's official attempt.
        var competitorRef = this.competitors[competitorNumber - 1];
        var fillers = this.competitors.Where(c => c != competitorRef).Take(3).ToImmutableArray();

        this.reflightGroupId = await ApiClient.PostCommandAsync<GroupId>(
            Client,
            "/append-reflight-group",
            new AppendReflightGroup(this.competitionId, 0, 1, 1, [competitorRef, .. fillers], "Safety area contact"));

        this.reflightEntryId = await ApiClient.PostCommandAsync<EntryId>(
            Client,
            "/open-entry",
            new OpenEntry(this.competitionId, 0, 1, 1, this.reflightGroupId, competitorRef, ReflightRole.Entitled));
    }

    [Given(@"^the reflight entry has flown flight (\d+)$")]
    public async Task GivenTheReflightEntryHasFlownFlight(int sequence)
    {
        this.reflightEntryId.Should().NotBeNull("the reflight must be granted before its entry flies");

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(this.reflightEntryId!.Value, sequence));
        await CaptureAsync(this.reflightEntryId.Value, sequence, "flightTime", MeasuredValue.Of(170m));
    }

    // ---------------------------------------------------------------- When: recording penalties

    [When(@"^the CD records a ([a-zA-Z]+) penalty on flight (\d+) for competitor (\d+)$")]
    public async Task WhenTheCdRecordsAPenaltyOnFlight(string infractionType, int flightSequence, int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        await RecordEntryPenaltyAsync(this.entryIdByCompetitor[competitorRef], infractionType, PenaltyScope.Flight, flightSequence);
    }

    [When(@"^the CD records a ([a-zA-Z]+) penalty with (\d+) occurrences? on flight (\d+) for competitor (\d+)$")]
    public async Task WhenTheCdRecordsAPenaltyWithOccurrences(string infractionType, int occurrences, int flightSequence, int competitorNumber)
    {
        // Occurrences are separate records of the same infraction type on the
        // same attempt — GetEntryPenalties groups them (ScoringService.cs), and
        // PerOccurrence accrual multiplies the points by their count.
        var competitorRef = this.competitors[competitorNumber - 1];
        foreach (var _ in Enumerable.Range(0, occurrences))
        {
            await RecordEntryPenaltyAsync(this.entryIdByCompetitor[competitorRef], infractionType, PenaltyScope.Flight, flightSequence);
        }
    }

    [When(@"^the CD records an? ([a-zA-Z]+) penalty against competitor (\d+)'s entry$")]
    public async Task WhenTheCdRecordsAPenaltyAgainstCompetitorsEntry(string infractionType, int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        await RecordEntryPenaltyAsync(this.entryIdByCompetitor[competitorRef], infractionType, PenaltyScope.Entry, null);
    }

    [When(@"^the CD records a ([a-zA-Z]+) penalty on flight (\d+) of the original entry for competitor (\d+)$")]
    public async Task WhenTheCdRecordsAPenaltyOnFlightOfTheOriginalEntry(string infractionType, int flightSequence, int competitorNumber)
    {
        this.originalEntryId.Should().NotBeNull("the original entry must have flown first");
        await RecordEntryPenaltyAsync(this.originalEntryId!.Value, infractionType, PenaltyScope.Flight, flightSequence);
    }

    [When(@"^the CD records a ([a-zA-Z]+) penalty on flight (\d+) of the reflight entry for competitor (\d+)$")]
    public async Task WhenTheCdRecordsAPenaltyOnFlightOfTheReflightEntry(string infractionType, int flightSequence, int competitorNumber)
    {
        this.reflightEntryId.Should().NotBeNull("the reflight entry must have flown first");
        await RecordEntryPenaltyAsync(this.reflightEntryId!.Value, infractionType, PenaltyScope.Flight, flightSequence);
    }

    [When(@"^the CD attempts to record a ([a-zA-Z]+) penalty on flight (\d+) for competitor (\d+)$")]
    public async Task WhenTheCdAttemptsToRecordAPenaltyOnFlight(string infractionType, int flightSequence, int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        this.lastResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-entry-penalty",
            new RecordEntryPenalty(this.entryIdByCompetitor[competitorRef], infractionType, PenaltyScope.Flight, flightSequence, "the contest director"));
    }

    [When(@"^the CD attempts to record a ([a-zA-Z]+) penalty without a flight sequence for competitor (\d+)$")]
    public async Task WhenTheCdAttemptsToRecordAPenaltyWithoutAFlightSequence(string infractionType, int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        this.lastResponse = await ApiClient.PostCommandRawAsync(
            Client,
            "/record-entry-penalty",
            new RecordEntryPenalty(this.entryIdByCompetitor[competitorRef], infractionType, PenaltyScope.Flight, null, "the contest director"));
    }

    // ---------------------------------------------------------------- F3B scenarios

    // The F3B seed's Task A (Duration) is task-round 1 and Task B (Distance) is
    // task-round 2 of round 1; each is flown as one flight. Duration flies the
    // landing distance at 20 m, which scores no landing bonus, so the raw is
    // exactly the flight time (to 600 points).
    private decimal totalBeforePenalty;

    [Given("^the F3B class definition is published$")]
    public async Task GivenTheF3BClassDefinitionIsPublished()
    {
        this.fixtureFlightTime = 170m;
        this.classContentHash = await ApiClient.PostCommandAsync<string>(
            Client, "/publish-class-definition", new PublishClassDefinition(F3BDefinition));
        this.publishedClassIsF5K = false;
    }

    [Given("^the F3B preliminary phase is drawn for a single round$")]
    public async Task GivenTheF3BPreliminaryPhaseIsDrawnForASingleRound()
    {
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, 1));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given(@"^the F3B preliminary phase is drawn for (\d+) rounds$")]
    public async Task GivenTheF3BPreliminaryPhaseIsDrawnForRounds(int rounds)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/draw-phase", new DrawPhase(this.competitionId, rounds));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given(@"^competitor (\d+) flew Duration for (\d+) seconds, beating a clubmate who flew (\d+) seconds$")]
    public async Task GivenCompetitorFlewDurationBeatingAClubmate(int competitorNumber, decimal seconds, decimal clubmateSeconds)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        seconds.Should().BeLessThanOrEqualTo(600m, "the baseline assumes no overtime deduction");

        this.entryIdByCompetitor[competitorRef] = await FlyF3BDurationAsync(competitorRef, 1, seconds);
        await FlyF3BDurationAsync(await ClubmateInAsync(1, competitorRef), 1, clubmateSeconds);
        this.entryBaselineByCompetitor[competitorRef] = seconds;
    }

    [Given("^competitor (\\d+) won both Duration and Distance in round 1 and the competition totals are noted$")]
    public async Task GivenCompetitorWonDurationAndDistanceAndTotalsAreNoted(int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        await WinF3BDurationAndDistanceAsync(competitorRef, 1);

        await NoteTotalAsync(competitorRef);
        this.totalBeforePenalty.Should().BeGreaterThan(1300m, "winning two tasks leaves a total above the largest combined deduction");
    }

    [Given("^competitor (\\d+) won both Duration and Distance in rounds 1 and 2 and the competition totals are noted$")]
    public async Task GivenCompetitorWonDurationAndDistanceInTwoRoundsAndTotalsAreNoted(int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        await WinF3BDurationAndDistanceAsync(competitorRef, 1);
        await WinF3BDurationAndDistanceAsync(competitorRef, 2);

        await NoteTotalAsync(competitorRef);
        this.totalBeforePenalty.Should().BeGreaterThan(2000m, "winning four tasks leaves a total above a 2000-point deduction");
    }

    [When(@"^the CD records an? ([a-zA-Z]+) penalty against competitor (\d+) in round (\d+)'s (Duration|Distance) task-round$")]
    public async Task WhenTheCdRecordsACompetitionPenaltyInATaskRound(string infractionType, int competitorNumber, int round, string task)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, infractionType, PenaltyScope.Competition,
                this.competitors[competitorNumber - 1], F3BTaskRound(round, task), "the contest director"));
    }

    [When(@"^the CD records an? ([a-zA-Z]+) penalty against competitor (\d+) in round (\d+)'s (Duration|Distance) task-round naming flight (\d+)$")]
    public async Task WhenTheCdRecordsACompetitionPenaltyNamingAFlight(
        string infractionType, int competitorNumber, int round, string task, int flight)
    {
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty",
            new RecordCompetitionPenalty(
                this.competitionId, infractionType, PenaltyScope.TaskRound,
                this.competitors[competitorNumber - 1], F3BTaskRound(round, task), "the contest director", flight));
    }

    [When(@"^the CD attempts to record an? ([a-zA-Z]+) penalty against competitor (\d+) without a task-round$")]
    public async Task WhenTheCdAttemptsToRecordAPenaltyWithoutATaskRound(string infractionType, int competitorNumber) =>
        this.lastResponse = await ApiClient.PostCommandRawAsync(
            Client, "/record-competition-penalty", RoundlessPenalty(infractionType, competitorNumber));

    [When(@"^the CD records an? ([a-zA-Z]+) penalty against competitor (\d+) without a task-round$")]
    public async Task WhenTheCdRecordsAPenaltyWithoutATaskRound(string infractionType, int competitorNumber) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-competition-penalty", RoundlessPenalty(infractionType, competitorNumber));

    [When(@"^the CD records a discretionary deduction of (\d+) points against competitor (\d+) without a task-round$")]
    public async Task WhenTheCdRecordsADiscretionaryDeductionWithoutATaskRound(decimal points, int competitorNumber) =>
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/record-discretionary-penalty",
            new RecordDiscretionaryPenalty(
                this.competitionId, this.competitors[competitorNumber - 1], null,
                new PenaltyEffectSpec(PenaltyEffect.DeductPoints, points), "conduct at the launch point", "the contest director"));

    [Then("^the competition's penalty list is empty$")]
    public async Task ThenTheCompetitionsPenaltyListIsEmpty() =>
        (await PenaltyListAsync()).Should().BeEmpty();

    [Then(@"^the competition's penalty list holds (\d+) penalties$")]
    public async Task ThenTheCompetitionsPenaltyListHolds(int count) =>
        (await PenaltyListAsync()).Should().HaveCount(count);

    [Then(@"^the competition's penalty list shows flights (\d+) and (\d+)$")]
    public async Task ThenTheCompetitionsPenaltyListShowsFlights(int first, int second) =>
        (await PenaltyListAsync()).Select(p => p.FlightSequence).Should().Equal(first, second);

    // ---------------------------------------------------------------- F3F-shaped cap across rounds

    [Given("^the preliminary phase is drawn for 4 rounds of different tasks$")]
    public async Task GivenThePreliminaryPhaseIsDrawnForFourRounds()
    {
        // A catalogue-choice phase that flies a different task each round.
        await ApiClient.PostCommandAsync<CompetitionId>(
            Client, "/draw-phase", new DrawPhase(this.competitionId, 4, ["C", "A", "B", "D"]));
        await ApiClient.PostCommandAsync<CompetitionId>(Client, "/accept-draw", new AcceptDraw(this.competitionId));
    }

    [Given(@"^competitor (\d+) has won rounds 1 and 2 and the competition totals are noted$")]
    public async Task GivenCompetitorHasWonRoundsOneAndTwoAndTotalsAreNoted(int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        foreach (var round in new[] { 1, 2 })
        {
            var group = await GroupOfAsync(1, competitorRef, round);
            var entryId = await ApiClient.PostCommandAsync<EntryId>(
                Client, "/open-entry", new OpenEntry(this.competitionId, 0, round, 1, group.Id, competitorRef));
            await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, 1));
            await CaptureAsync(entryId, 1, "flightTime", MeasuredValue.Of(170m));
        }

        await NoteTotalAsync(competitorRef);
        this.totalBeforePenalty.Should().BeGreaterThan(1500m, "two rounds won leave a total above both capped deductions");
    }

    [When(@"^the CD records (\d+) ([a-zA-Z]+) penalties against competitor (\d+) in round (\d+)'s task-round$")]
    public async Task WhenTheCdRecordsSeveralPenaltiesInARoundsTaskRound(
        int count, string infractionType, int competitorNumber, int round)
    {
        foreach (var _ in Enumerable.Range(0, count))
        {
            await ApiClient.PostCommandAsync<CompetitionId>(
                Client, "/record-competition-penalty",
                new RecordCompetitionPenalty(
                    this.competitionId, infractionType, PenaltyScope.TaskRound,
                    this.competitors[competitorNumber - 1], new TaskRoundCoordinate(0, round, 1), "the contest director"));
        }
    }

    private static TaskRoundCoordinate F3BTaskRound(int round, string task) => new(0, round, task == "Duration" ? 1 : 2);

    private RecordCompetitionPenalty RoundlessPenalty(string infractionType, int competitorNumber) =>
        new(this.competitionId, infractionType, PenaltyScope.Competition,
            this.competitors[competitorNumber - 1], null, "the contest director");

    private async Task<List<CompetitionPenaltyView>> PenaltyListAsync() =>
        await ApiClient.GetAsync<List<CompetitionPenaltyView>>(
            Client, new Uri($"/competition-penalties?id={this.competitionId.Value}", UriKind.Relative));

    private async Task NoteTotalAsync(CompetitorId competitorRef) =>
        this.totalBeforePenalty = (await CompetitionResultAsync()).Scores.Single(s => s.CompetitorRef == competitorRef).Score;

    private async Task WinF3BDurationAndDistanceAsync(CompetitorId competitorRef, int round)
    {
        await FlyF3BDurationAsync(competitorRef, 1, 600m, round);
        await FlyF3BDurationAsync(await ClubmateInAsync(1, competitorRef, round), 1, 500m, round);
        await FlyF3BDistanceAsync(competitorRef, 8m, round);
        await FlyF3BDistanceAsync(await ClubmateInAsync(2, competitorRef, round), 7m, round);
    }

    [Then(@"^competitor (\d+)'s competition total is (\d+) points lower$")]
    public async Task ThenCompetitorsCompetitionTotalIsPointsLower(int competitorNumber, decimal deduction)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        var after = (await CompetitionResultAsync()).Scores.Single(s => s.CompetitorRef == competitorRef).Score;

        after.Should().Be(this.totalBeforePenalty - deduction);
    }

    [Then(@"^competitor (\d+) is disqualified and holds no placing$")]
    public async Task ThenCompetitorIsDisqualifiedAndHoldsNoPlacing(int competitorNumber)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        var score = (await CompetitionResultAsync()).Scores.Single(s => s.CompetitorRef == competitorRef);

        score.Disqualified.Should().BeTrue();
        score.Placing.Should().BeNull();
    }

    private async Task<CompetitionScoreView> CompetitionResultAsync() =>
        await ApiClient.GetAsync<CompetitionScoreView>(
            Client, new Uri($"/competition-result?competitionRef={this.competitionId.Value}", UriKind.RelativeOrAbsolute));

    private async Task<CompetitorId> ClubmateInAsync(int taskRoundOrdinal, CompetitorId competitorRef, int roundOrdinal = 1)
    {
        var group = await GroupOfAsync(taskRoundOrdinal, competitorRef, roundOrdinal);
        return group.CompetitorRefs.First(c => c != competitorRef);
    }

    private async Task<Domain.Competitions.Group> GroupOfAsync(int taskRoundOrdinal, CompetitorId competitorRef, int roundOrdinal = 1)
    {
        var view = await ApiClient.GetAsync<CompetitionView>(
            Client, new Uri($"/competition?id={this.competitionId.Value}", UriKind.RelativeOrAbsolute));
        var round = view.Competition.Phases.Single().Rounds.Single(r => r.Ordinal == roundOrdinal);
        var taskRound = round.TaskRounds.Single(tr => tr.Ordinal == taskRoundOrdinal);
        return taskRound.Groups.Single(g => g.CompetitorRefs.Contains(competitorRef));
    }

    private async Task<EntryId> FlyF3BDurationAsync(CompetitorId competitorRef, int taskRoundOrdinal, decimal seconds, int roundOrdinal = 1)
    {
        var entryId = await OpenF3BEntryAsync(competitorRef, taskRoundOrdinal, roundOrdinal);
        await CaptureAsync(entryId, 1, "flightTime", MeasuredValue.Of(seconds));
        await CaptureAsync(entryId, 1, "landingDistance", MeasuredValue.Of(20m));
        return entryId;
    }

    private async Task FlyF3BDistanceAsync(CompetitorId competitorRef, decimal legs, int roundOrdinal = 1)
    {
        var entryId = await OpenF3BEntryAsync(competitorRef, 2, roundOrdinal);
        await CaptureAsync(entryId, 1, "legs", MeasuredValue.Of(legs));
    }

    private async Task<EntryId> OpenF3BEntryAsync(CompetitorId competitorRef, int taskRoundOrdinal, int roundOrdinal)
    {
        var group = await GroupOfAsync(taskRoundOrdinal, competitorRef, roundOrdinal);
        var entryId = await ApiClient.PostCommandAsync<EntryId>(
            Client, "/open-entry", new OpenEntry(this.competitionId, 0, roundOrdinal, taskRoundOrdinal, group.Id, competitorRef));
        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, 1));
        return entryId;
    }

    // ---------------------------------------------------------------- Then: scoring

    [Then(@"^competitor (\d+)'s total penalty deduction is (\d+) points$")]
    public async Task ThenCompetitorsTotalPenaltyDeductionIs(int competitorNumber, decimal expectedDeduction)
    {
        var competitorRef = this.competitors[competitorNumber - 1];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - expectedDeduction,
            "the raw the engine applies penalties to is the entry's unpenalised total minus the surviving deductions");
    }

    [Then(@"^competitor (\d+)'s flight (\d+) and flight (\d+) scores are each penalised (\d+) points$")]
    public async Task ThenCompetitorsFlightScoresAreEachPenalised(int competitorNumber, int flight1, int flight2, decimal expectedEach)
    {
        // "Each penalised" is the per-attempt claim: both attempts' penalties
        // survive exclusion-group resolution, so the entry's raw is short by
        // exactly two full charges (and two short of the clean baseline). A
        // per-Entry engine would collapse them to one charge. The deduction
        // lands on the entry's raw because the engine routes Flight-scoped
        // records to the task-round stage (PenaltyEngine.ApplyRawPenalties),
        // not to per-flight columns.
        var competitorRef = this.competitors[competitorNumber - 1];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - (expectedEach * 2),
            $"attempts {flight1} and {flight2} each charge {expectedEach} — the exclusion group resolves per attempt, not per entry");
    }

    [Then(@"^only the ([a-zA-Z]+) penalty on flight (\d+) is applied$")]
    public async Task ThenOnlyThePenaltyOnFlightIsApplied(string infractionType, int flightSequence)
    {
        // The exclusion-group collapse within one attempt: two different safety
        // infractions on the same flight leave only the highest (the 300-point
        // person contact), so the raw is short by 300 — not the 400 a
        // no-suppression engine would produce.
        var competitorRef = this.competitors[0];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - 300m,
            $"on attempt {flightSequence} the safetyInfraction group collapses to its highest deduction; {infractionType} was suppressed");
    }

    [Then(@"^both the flight (\d+) and flight (\d+) penalties are applied$")]
    public async Task ThenBothTheFlightPenaltiesAreApplied(int flight1, int flight2)
    {
        // Different attempts are independent exclusion scopes (story invariant
        // 3): each attempt's highest penalty survives, so both charges land.
        var competitorRef = this.competitors[0];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - 400m,
            $"attempts {flight1} and {flight2} each resolve their own safetyInfraction group — object contact (100) on one, person contact (300) on the other");
    }

    [Then(@"^competitor (\d+) receives exactly one ZeroRound penalty$")]
    public async Task ThenCompetitorReceivesExactlyOneZeroRoundPenalty(int competitorNumber)
    {
        // The ZeroRound effect acts at the task-round stage (D-A1): the entry's
        // TaskResult zeroes to NoResult — the whole round's score is zero for
        // that competitor, whatever the number of flights they flew.
        var competitorRef = this.competitors[competitorNumber - 1];
        var row = await FetchRowAsync(competitorRef);

        row.State.Should().Be(TaskResultState.NoResult, "ZeroRound zeroes the entry's whole round score");
        row.RawScore.Should().Be(0m);
    }

    [Then("^the penalty is not multiplied by the number of flights$")]
    public async Task ThenThePenaltyIsNotMultipliedByTheNumberOfFlights()
    {
        // The multiplication check: one NoResult row for the competitor — not
        // three (one per attempt). A per-attempt ZeroRound application that
        // multiplied would still be NoResult, so the row count is the pin.
        var views = await FetchAllGroupViewsAsync();
        var rows = views.SelectMany(v => v.Results).Where(r => r.CompetitorRef == this.competitors[0]).ToImmutableArray();

        rows.Should().ContainSingle("the entry-scoped penalty zeroes the entry once, not once per flight");
        rows[0].State.Should().Be(TaskResultState.NoResult);
    }

    [Then(@"^competitor (\d+)'s total launch height deduction is (\d+) points \((\d+) occurrences × (\d+)\)$")]
    public async Task ThenCompetitorsTotalLaunchHeightDeductionIs(int competitorNumber, decimal expectedTotal, int occurrences, decimal perOccurrence)
    {
        (occurrences * perOccurrence).Should().Be(expectedTotal, "the scenario states its own arithmetic");

        var competitorRef = this.competitors[competitorNumber - 1];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - expectedTotal,
            "PerOccurrence accrual charges points × total occurrences across all flights — 2 on flight 1 plus 1 on flight 2, summed");
    }

    [Then(@"^competitor (\d+)'s total penalty deduction is (\d+) points \((\d+) × (\d+)\)$")]
    public async Task ThenCompetitorsTotalPenaltyDeductionIsWithBreakdown(int competitorNumber, decimal expectedTotal, int groups, decimal perGroup)
    {
        (groups * perGroup).Should().Be(expectedTotal, "the scenario states its own arithmetic");

        var competitorRef = this.competitors[competitorNumber - 1];
        var unpenalised = this.entryBaselineByCompetitor[competitorRef];

        var row = await FetchRowAsync(competitorRef);
        row.PreNormalisationScore.Should().Be(
            unpenalised - expectedTotal,
            "three independent (infraction type, flight sequence) groups — flights 1 and 2 plus the Entry scope — each charge the full 150");
    }

    [Then(@"^both entries are penalised (\d+) points each$")]
    public async Task ThenBothEntriesArePenalisedEach(decimal expectedEach)
    {
        // Rows are per Entry (ScoreTaskRound.cs): the original entry's row and
        // the reflight entry's row each carry their own penalty deduction —
        // and each entry's exclusion evaluation is its own scope.
        this.originalEntryId.Should().NotBeNull();
        this.reflightEntryId.Should().NotBeNull();

        var views = await FetchAllGroupViewsAsync();
        var rows = views.SelectMany(v => v.Results).Where(r => r.CompetitorRef == this.competitors[0]).ToImmutableArray();

        rows.Should().HaveCount(2, "the original and the reflight are two live entries, so two rows");

        var originalRow = rows.Single(r => r.Role == ReflightRole.Original);
        var reflightRow = rows.Single(r => r.Role == ReflightRole.Entitled);

        originalRow.PreNormalisationScore.Should().Be(170m - expectedEach, "the original entry's own deduction");
        reflightRow.PreNormalisationScore.Should().Be(170m - expectedEach, "the reflight entry's own deduction");
    }

    [Then("^the original entry's penalty does not suppress the reflight entry's penalty$")]
    public async Task ThenTheOriginalEntrysPenaltyDoesNotSuppressTheReflightEntrysPenalty()
    {
        // Each entry is its own exclusion evaluation scope, so the reflight's
        // charge survived the original's — its raw is short by the reflight's
        // own 100-point object contact, not restored to the unpenalised 170.
        this.reflightEntryId.Should().NotBeNull();

        var views = await FetchAllGroupViewsAsync();
        var reflightRow = views.SelectMany(v => v.Results)
            .Single(r => r.CompetitorRef == this.competitors[0] && r.Role == ReflightRole.Entitled);

        reflightRow.PreNormalisationScore.Should().Be(
            170m - 100m,
            "the reflight entry's own flight 1 penalty applies in full — the original entry's penalty is not its own evaluation scope");
    }

    [Then(@"^the request is refused with error ""([^""]*)""$")]
    public async Task ThenTheRequestIsRefusedWithError(string errorCode)
    {
        this.lastResponse!.StatusCode.Should().Be(HttpStatusCode.BadRequest, "the decide function refused the record");

        var problem = await this.lastResponse.Content.ReadFromJsonAsync<ProblemDetails>(
            ApiClient.Options, cancellationToken: Xunit.TestContext.Current.CancellationToken);
        problem.Should().NotBeNull();
        problem.Title.Should().Be(errorCode);
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Opens the competitor's Entry (if not already open), opens the
    /// flight, and captures the flight time. For F5K the launch-altitude metric
    /// is demanded (no assumption — SeedF5K.cs), so it is captured at the NLH
    /// (60 m), where the launch bands score exactly zero; every other metric
    /// the task declares is a recorded-exception flag that resolves to
    /// compliance when absent.</summary>
    private async Task<EntryId> FlyAsync(CompetitorId competitorRef, int sequence)
    {
        if (!this.entryIdByCompetitor.TryGetValue(competitorRef, out var entryId))
        {
            entryId = await ApiClient.PostCommandAsync<EntryId>(
                Client, "/open-entry", new OpenEntry(this.competitionId, 0, 1, 1, this.groupId, competitorRef));
            this.entryIdByCompetitor[competitorRef] = entryId;
        }

        await ApiClient.PostCommandAsync<EntryId>(Client, "/open-flight", new OpenFlight(entryId, sequence));
        await CaptureAsync(entryId, sequence, "flightTime", MeasuredValue.Of(this.fixtureFlightTime));
        if (this.publishedClassIsF5K)
        {
            await CaptureAsync(entryId, sequence, "launchAltitude", MeasuredValue.Of(60m));
        }

        if (!this.flightTimesByCompetitor.TryGetValue(competitorRef, out var times))
        {
            times = [];
            this.flightTimesByCompetitor[competitorRef] = times;
        }
        times[sequence] = this.fixtureFlightTime;
        this.entryBaselineByCompetitor[competitorRef] = times.Values.Sum();

        return entryId;
    }

    private static async Task CaptureAsync(EntryId entryId, int sequence, string metric, MeasuredValue value) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client, "/capture-measurement", new CaptureMeasurement(entryId, sequence, metric, value));

    private static async Task RecordEntryPenaltyAsync(EntryId entryId, string infractionType, PenaltyScope scope, int? flightSequence) =>
        await ApiClient.PostCommandAsync<EntryId>(
            Client,
            "/record-entry-penalty",
            new RecordEntryPenalty(entryId, infractionType, scope, flightSequence, "the contest director"));

    private async Task<List<GroupScoreView>> FetchAllGroupViewsAsync()
    {
        var url = $"/task-round-result?competitionRef={this.competitionId.Value}&phaseOrdinal=0&roundOrdinal=1&taskRoundOrdinal=1";
        return await ApiClient.GetAsync<List<GroupScoreView>>(Client, new Uri(url, UriKind.RelativeOrAbsolute));
    }

    private async Task<CompetitorTaskResultView> FetchRowAsync(CompetitorId competitorRef)
    {
        var views = await FetchAllGroupViewsAsync();
        var rows = views.SelectMany(v => v.Results).Where(r => r.CompetitorRef == competitorRef).ToImmutableArray();

        rows.Should().ContainSingle("the scenario flies one entry per competitor");
        return rows[0];
    }

    private static ImmutableArray<int> ParseFlightList(string flightList) =>
        [.. DigitsRegex.Matches(flightList).Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))];

    [GeneratedRegex(@"\d+")]
    private static partial Regex DigitsRegex { get; }
}
