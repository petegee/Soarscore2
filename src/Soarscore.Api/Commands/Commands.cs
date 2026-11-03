using Soarscore.Api.Routing;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;

namespace Soarscore.Api.Commands;

// CA1724: the type was named `Commands`, clashing with the external namespace
// JasperFx.CodeGeneration.Commands; the verb-named extension method
// (MapCommands) is the actual surface, so the type now names its role.
internal static class CommandEndpoints
{
    // Verbs, never nouns (high-level-architecture.md "intent-based").
    public static WebApplication MapCommands(this WebApplication app)
    {
        app.MapCommand<RegisterPerson, PersonId>("/register-person");
        app.MapCommand<RenamePerson, PersonId>("/rename-person");
        app.MapCommand<ChangePersonContactDetails, PersonId>("/change-person-contact-details");
        app.MapCommand<ChangePersonClubAffiliation, PersonId>("/change-person-club-affiliation");

        // authentication-and-authorisation.md WI-9 step 7: the sign-in,
        // role and capture-policy verbs. No body field ever carries the
        // caller's identity — it comes from the validated token (LinkSignIn
        // is bodiless: both an empty body and {} reach the handler).
        app.MapBodilessCommand<LinkSignIn, LinkSignInResult>("/link-sign-in");
        app.MapCommand<GrantRole, PersonId>("/grant-role");
        app.MapCommand<RevokeRole, PersonId>("/revoke-role");
        app.MapCommand<ConfigureCapturePolicy, CompetitionId>("/configure-capture-policy");
        app.MapCommand<BindIdentity, PersonId>("/bind-identity");

        app.MapCommand<PublishClassDefinition, string>("/publish-class-definition");

        app.MapCommand<CreateCompetition, CompetitionId>("/create-competition");
        app.MapCommand<RegisterCompetitor, CompetitorId>("/register-competitor");
        app.MapCommand<WithdrawCompetitor, CompetitorId>("/withdraw-competitor");
        app.MapCommand<DrawPhase, CompetitionId>("/draw-phase");
        app.MapCommand<PrescribeDraw, CompetitionId>("/prescribe-draw");
        app.MapCommand<AcceptDraw, CompetitionId>("/accept-draw");
        app.MapCommand<RejectDraw, CompetitionId>("/reject-draw");
        app.MapCommand<BindParameter, CompetitionId>("/bind-parameter");
        app.MapCommand<DeclareInstruments, CompetitionId>("/declare-instruments");
        app.MapCommand<CorrectInstrumentDeclaration, CompetitionId>("/correct-instrument-declaration");
        app.MapCommand<CompleteTaskRound, CompetitionId>("/complete-task-round");
        app.MapCommand<ReopenTaskRound, CompetitionId>("/reopen-task-round");
        app.MapCommand<AnnulTaskRound, CompetitionId>("/annul-task-round");
        app.MapCommand<FinaliseCompetition, CompetitionId>("/finalise-competition");
        app.MapCommand<RecordCompetitionPenalty, CompetitionId>("/record-competition-penalty");
        app.MapCommand<RecordDiscretionaryPenalty, CompetitionId>("/record-discretionary-penalty");
        app.MapCommand<AppendReflightGroup, GroupId>("/append-reflight-group");
        app.MapCommand<AssignGroupSpots, GroupId>("/assign-group-spots");
        app.MapCommand<RecordReflightRuling, CompetitionId>("/record-reflight-ruling");
        app.MapCommand<RecordTieBreakOutcome, CompetitionId>("/record-tie-break-outcome");

        app.MapCommand<DefineScoringTeam, ScoringTeamId>("/define-scoring-team");
        app.MapCommand<DefineProtectionGroup, ProtectionGroupId>("/define-protection-group");
        app.MapCommand<AssignScoringTeamMembership, CompetitionId>("/assign-scoring-team-membership");
        app.MapCommand<ClearScoringTeamMembership, CompetitionId>("/clear-scoring-team-membership");
        app.MapCommand<AddProtectionGroupMember, CompetitionId>("/add-protection-group-member");
        app.MapCommand<RemoveProtectionGroupMember, CompetitionId>("/remove-protection-group-member");
        app.MapCommand<ProtectScoringTeam, ProtectionGroupId>("/protect-scoring-team");
        app.MapCommand<ConfigureTeamClassification, CompetitionId>("/configure-team-classification");
        app.MapCommand<ConfigureBackToBackPolicy, CompetitionId>("/configure-back-to-back-policy");

        app.MapCommand<OpenEntry, EntryId>("/open-entry");
        app.MapCommand<OpenFlight, EntryId>("/open-flight");
        app.MapCommand<CaptureMeasurement, EntryId>("/capture-measurement");
        app.MapCommand<AmendMeasurement, EntryId>("/amend-measurement");
        app.MapCommand<AnnulEntry, EntryId>("/annul-entry");
        app.MapCommand<RecordEntryPenalty, EntryId>("/record-entry-penalty");

        // pilot-groups.md WI-7 — an organiser's pilot-group working sets.
        // Verbs, never nouns; the owner never comes from the body.
        app.MapCommand<CreatePilotGroup, PilotGroupId>("/create-pilot-group");
        app.MapCommand<RenamePilotGroup, PilotGroupId>("/rename-pilot-group");
        app.MapCommand<AddPilotGroupMember, PilotGroupId>("/add-pilot-group-member");
        app.MapCommand<RemovePilotGroupMember, PilotGroupId>("/remove-pilot-group-member");
        app.MapCommand<DeletePilotGroup, PilotGroupId>("/delete-pilot-group");

        return app;
    }
}
