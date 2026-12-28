using Soarscore.Api.Routing;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Queries.Tapes;
using Soarscore.Application.Tapes;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Api.Queries;

// CA1724: "Queries" would clash with its containing namespace Soarscore.Api.Queries.
internal static class QueryEndpoints
{
    // Verbs, never nouns: routes are intent-based.
    public static WebApplication MapQueries(this WebApplication app)
    {
        app.MapQuery<FindPeople, IReadOnlyList<PersonSummary>>("/people");
        app.MapQuery<GetPerson, Person>("/person");
        app.MapQuery<WhoAmI, CurrentUserView>("/who-am-i");

        // The owner is implicit, so there is nothing to spoof.
        app.MapQuery<FindMyPilotGroups, IReadOnlyList<PilotGroupSummary>>("/pilot-groups");
        app.MapQuery<GetPilotGroup, PilotGroupView>("/pilot-group");

        app.MapQuery<FindClassDefinitions, IReadOnlyList<ClassDefinitionSummary>>("/class-definitions");
        app.MapQuery<GetClassDefinition, ClassDefinition>("/class-definition");

        // Read-only tape catalogue: GET only.
        app.MapQuery<FindTapes, IReadOnlyList<TapeView>>("/tapes");
        app.MapQuery<GetTape, TapeView>("/tape");

        app.MapQuery<FindCompetitions, IReadOnlyList<CompetitionSummary>>("/competitions");
        app.MapQuery<FindMyCompetitions, IReadOnlyList<MyCompetition>>("/my-competitions");
        app.MapQuery<GetCompetition, CompetitionView>("/competition");
        app.MapQuery<GetCompetitionEventLog, CompetitionEventLogView>("/competition-event-log");
        app.MapQuery<GetCompetitionPenalties, IReadOnlyList<CompetitionPenaltyView>>("/competition-penalties");
        app.MapQuery<GetPersonEventLog, EventLogStreamView>("/person-event-log");
        app.MapQuery<GetClassDefinitionEventLog, EventLogStreamView>("/class-definition-event-log");
        app.MapQuery<GetCompetitionRoster, CompetitionRosterView>("/competition-roster");

        app.MapQuery<FindEntries, IReadOnlyList<EntrySummary>>("/entries");
        app.MapQuery<GetEntry, EntryView>("/entry");
        // One task-round's entries in one consistent read, for a polled page.
        app.MapQuery<GetTaskRoundEntries, IReadOnlyList<EntryView>>("/task-round-entries");

        app.MapQuery<GetTaskRoundRecording, TaskRoundRecordingView>("/task-round-recording");

        app.MapQuery<ScoreTaskRound, IReadOnlyList<GroupScoreView>>("/task-round-result");
        app.MapQuery<ScoreCompetition, CompetitionScoreView>("/competition-result");
        app.MapQuery<GetCompetitionProgress, CompetitionProgressView>("/competition-progress");
        app.MapQuery<GetPendingTieBreaks, PendingTieBreaksView>("/competition-pending-tie-breaks");

        app.MapQuery<GetTeamRosters, TeamRostersView>("/competition-teams");
        app.MapQuery<ScoreTeamStandings, TeamStandingsView>("/competition-team-result");
        app.MapQuery<GetDrawProtectionDiagnostics, DrawProtectionDiagnosticsView>("/draw-diagnostics");
        app.MapQuery<GetDrawMatrix, DrawMatrixView>("/draw-matrix");

        return app;
    }
}
