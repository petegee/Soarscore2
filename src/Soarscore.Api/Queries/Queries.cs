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

// CA1724: the type was named `Queries`, clashing with its own containing
// namespace Soarscore.Api.Queries; the verb-named extension method
// (MapQueries) is the actual surface, so the type now names its role.
internal static class QueryEndpoints
{
    // Verbs, never nouns (high-level-architecture.md "intent-based").
    public static WebApplication MapQueries(this WebApplication app)
    {
        app.MapQuery<FindPeople, IReadOnlyList<PersonSummary>>("/people");
        app.MapQuery<GetPerson, Person>("/person");
        app.MapQuery<WhoAmI, CurrentUserView>("/who-am-i");

        // pilot-groups.md WI-7 — the picker list (owner implicit, nothing to
        // spoof) and the single-group fold with member names.
        app.MapQuery<FindMyPilotGroups, IReadOnlyList<PilotGroupSummary>>("/pilot-groups");
        app.MapQuery<GetPilotGroup, PilotGroupView>("/pilot-group");

        app.MapQuery<FindClassDefinitions, IReadOnlyList<ClassDefinitionSummary>>("/class-definitions");
        app.MapQuery<GetClassDefinition, ClassDefinition>("/class-definition");

        // ss_tape-catalogue-on-the-wire.md WI-2: the read-only tape catalogue
        // (list + single get by file stem for the picker detail pane). GET only.
        app.MapQuery<FindTapes, IReadOnlyList<TapeView>>("/tapes");
        app.MapQuery<GetTape, TapeView>("/tape");

        app.MapQuery<FindCompetitions, IReadOnlyList<CompetitionSummary>>("/competitions");
        app.MapQuery<GetCompetition, CompetitionView>("/competition");
        app.MapQuery<GetCompetitionEventLog, CompetitionEventLogView>("/competition-event-log");
        app.MapQuery<GetCompetitionPenalties, IReadOnlyList<CompetitionPenaltyView>>("/competition-penalties");
        app.MapQuery<GetPersonEventLog, EventLogStreamView>("/person-event-log");
        app.MapQuery<GetClassDefinitionEventLog, EventLogStreamView>("/class-definition-event-log");
        app.MapQuery<GetCompetitionRoster, CompetitionRosterView>("/competition-roster");

        app.MapQuery<FindEntries, IReadOnlyList<EntrySummary>>("/entries");
        app.MapQuery<GetEntry, EntryView>("/entry");
        // ui_task-round-entries-read.md WI-3: one task-round's Entries as
        // EntryView, one consistent read for the Score area's polled page.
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
