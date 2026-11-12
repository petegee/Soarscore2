// rem_auth-test-coverage-gaps.md WI-1/I1 — the documented §Per-command
// policy table, encoded once as the oracle BOTH authorisation tests read:
//
//   - CommandPolicyTableTests asserts the runtime CommandPolicyTable maps
//     every documented message to exactly the documented policy kind
//     (mapping oracle; a flipped or missing row fails here);
//   - AuthorizationPipelinePropertyTests' enforcement-totality property
//     asserts the pipeline's actual verdict per (MessageType, principal
//     state) cell against the kind this table names (verdict oracle; a flip
//     fails here too — the property reads the DOCUMENTED kind, never the
//     runtime table, so the two tests check the table from opposite sides).
//
// "O" = OrganiserPolicy, "A" = AuthenticatedPolicy,
// "S" = SelfOrOrganiserPolicy, "C" = CapturePolicyPolicy,
// "K" = ContactDetailsPolicy.

using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Queries.Tapes;

namespace Soarscore.Application.Tests.Auth;

public static class DocumentedPolicyTable
{
    public static readonly IReadOnlyDictionary<Type, string> Expected = new Dictionary<Type, string>
    {
        // ---- People (commands) -------------------------------------------------
        [typeof(RegisterPerson)] = "O",
        [typeof(RenamePerson)] = "S",
        [typeof(ChangePersonContactDetails)] = "K",
        [typeof(ChangePersonClubAffiliation)] = "S",

        // ---- Authentication ----------------------------------------------------
        [typeof(LinkSignIn)] = "A",
        [typeof(GrantRole)] = "O",
        [typeof(RevokeRole)] = "O",
        [typeof(ConfigureCapturePolicy)] = "O",
        [typeof(BindIdentity)] = "O",

        // ---- Competition classes (shared master data) --------------------------
        [typeof(PublishClassDefinition)] = "O",

        // ---- Competition commands (structure, rulings, CD authority) -----------
        [typeof(CreateCompetition)] = "O",
        [typeof(RegisterCompetitor)] = "O",
        [typeof(WithdrawCompetitor)] = "O",
        [typeof(DrawPhase)] = "O",
        [typeof(PrescribeDraw)] = "O",
        [typeof(AcceptDraw)] = "O",
        [typeof(RejectDraw)] = "O",
        [typeof(BindParameter)] = "O",
        [typeof(DeclareInstruments)] = "O",
        [typeof(CorrectInstrumentDeclaration)] = "O",
        [typeof(CompleteTaskRound)] = "O",
        [typeof(ReopenTaskRound)] = "O",
        [typeof(AnnulTaskRound)] = "O",
        [typeof(FinaliseCompetition)] = "O",
        [typeof(RecordCompetitionPenalty)] = "O",
        [typeof(RecordDiscretionaryPenalty)] = "O",
        [typeof(AppendReflightGroup)] = "O",
        [typeof(AssignGroupSpots)] = "O",
        [typeof(RecordReflightRuling)] = "O",
        [typeof(RecordTieBreakOutcome)] = "O",

        // ---- Team and protection-group commands (competition configuration) ----
        [typeof(DefineScoringTeam)] = "O",
        [typeof(AssignScoringTeamMembership)] = "O",
        [typeof(ClearScoringTeamMembership)] = "O",
        [typeof(ConfigureTeamClassification)] = "O",
        [typeof(ConfigureBackToBackPolicy)] = "O",
        [typeof(DefineProtectionGroup)] = "O",
        [typeof(AddProtectionGroupMember)] = "O",
        [typeof(RemoveProtectionGroupMember)] = "O",
        [typeof(ProtectScoringTeam)] = "O",

        // ---- Entry commands ----------------------------------------------------
        [typeof(OpenEntry)] = "C",
        [typeof(OpenFlight)] = "C",
        [typeof(CaptureMeasurement)] = "C",
        [typeof(AmendMeasurement)] = "C",
        [typeof(AnnulEntry)] = "O",
        [typeof(RecordEntryPenalty)] = "O",

        // ---- Pilot-group commands (organiser-owned setup master data) ----------
        [typeof(CreatePilotGroup)] = "O",
        [typeof(RenamePilotGroup)] = "O",
        [typeof(AddPilotGroupMember)] = "O",
        [typeof(RemovePilotGroupMember)] = "O",
        [typeof(DeletePilotGroup)] = "O",

        // ---- Queries — D4: authenticated principal by default ------------------
        [typeof(FindClassDefinitions)] = "A",
        [typeof(GetClassDefinition)] = "A",
        [typeof(FindTapes)] = "A",
        [typeof(GetTape)] = "A",
        [typeof(FindCompetitions)] = "A",
        [typeof(GetCompetition)] = "A",
        [typeof(GetCompetitionEventLog)] = "A",
        [typeof(GetCompetitionPenalties)] = "A",
        [typeof(GetPersonEventLog)] = "S",
        [typeof(GetClassDefinitionEventLog)] = "O",
        [typeof(GetCompetitionRoster)] = "A",
        [typeof(GetDrawProtectionDiagnostics)] = "A",
        [typeof(GetDrawMatrix)] = "A",
        [typeof(GetTeamRosters)] = "A",
        [typeof(FindEntries)] = "A",
        [typeof(GetEntry)] = "A",
        [typeof(GetTaskRoundEntries)] = "A",
        [typeof(FindPeople)] = "O",
        [typeof(GetPerson)] = "S",
        [typeof(FindMyPilotGroups)] = "A",
        [typeof(GetPilotGroup)] = "A",
        [typeof(GetPendingTieBreaks)] = "A",
        [typeof(GetCompetitionProgress)] = "A",
        [typeof(ScoreCompetition)] = "A",
        [typeof(ScoreTeamStandings)] = "A",
        [typeof(ScoreTaskRound)] = "A",
        [typeof(GetTaskRoundRecording)] = "A",
        [typeof(WhoAmI)] = "A",
    };
}
