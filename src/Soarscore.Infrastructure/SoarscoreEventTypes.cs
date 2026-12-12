// On-disk event names, shared so that store-to-store replay cannot drift; aliases match [JsonDerivedType].
// Add a line once a command appends a type: a missing one fails at runtime on both backends.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Infrastructure;

internal static class SoarscoreEventTypes
{
    /// <summary>CLR event type to its on-disk alias, in registration order.</summary>
    public static readonly IReadOnlyList<(Type Type, string Alias)> All =
    [
        (typeof(PersonRegistered), "personRegistered"),
        (typeof(PersonRenamed), "personRenamed"),
        (typeof(ContactDetailsChanged), "contactDetailsChanged"),
        (typeof(ClubAffiliationChanged), "clubAffiliationChanged"),

        (typeof(RoleGranted), "roleGranted"),
        (typeof(RoleRevoked), "roleRevoked"),
        (typeof(IdentityLinked), "identityLinked"),

        (typeof(ClassDefinitionPublished), "classDefinitionPublished"),
        (typeof(ClassDefinitionRetired), "classDefinitionRetired"),

        (typeof(CompetitionCreated), "competitionCreated"),
        (typeof(CompetitorRegistered), "competitorRegistered"),
        (typeof(CompetitorWithdrawn), "competitorWithdrawn"),
        (typeof(PhaseDrawn), "phaseDrawn"),
        (typeof(ParameterBound), "parameterBound"),
        (typeof(TaskRoundCompleted), "taskRoundCompleted"),
        (typeof(TaskRoundAnnulled), "taskRoundAnnulled"),
        (typeof(TaskRoundReopened), "taskRoundReopened"),
        (typeof(Finalised), "finalised"),
        (typeof(Soarscore.Domain.Competitions.PenaltyRecorded), "competitionPenaltyRecorded"),
        (typeof(ReflightGroupAppended), "reflightGroupAppended"),
        (typeof(ReflightRulingRecorded), "reflightRulingRecorded"),
        (typeof(TieBreakOutcomeRecorded), "tieBreakOutcomeRecorded"),
        (typeof(DrawAccepted), "drawAccepted"),
        (typeof(DrawRejected), "drawRejected"),
        (typeof(GroupSpotsAssigned), "groupSpotsAdded"),
        (typeof(InstrumentsDeclared), "instrumentsDeclared"),
        (typeof(InstrumentDeclarationCorrected), "instrumentDeclarationCorrected"),

        (typeof(CapturePolicyConfigured), "capturePolicyConfigured"),

        (typeof(ScoringTeamDefined), "scoringTeamDefined"),
        (typeof(ScoringTeamMembershipAssigned), "scoringTeamMembershipAssigned"),
        (typeof(ScoringTeamMembershipCleared), "scoringTeamMembershipCleared"),
        (typeof(ProtectionGroupDefined), "protectionGroupDefined"),
        (typeof(ProtectionGroupMemberAdded), "protectionGroupMemberAdded"),
        (typeof(ProtectionGroupMemberRemoved), "protectionGroupMemberRemoved"),
        (typeof(TeamClassificationConfigured), "teamClassificationConfigured"),
        (typeof(BackToBackPolicyConfigured), "backToBackPolicyConfigured"),

        (typeof(EntryOpened), "entryOpened"),
        (typeof(FlightOpened), "flightOpened"),
        (typeof(MeasurementCaptured), "measurementCaptured"),
        (typeof(MeasurementAmended), "measurementAmended"),
        (typeof(EntryAnnulled), "entryAnnulled"),
        (typeof(Soarscore.Domain.Entries.PenaltyRecorded), "entryPenaltyRecorded"),

        (typeof(PilotGroupCreated), "pilotGroupCreated"),
        (typeof(PilotGroupRenamed), "pilotGroupRenamed"),
        (typeof(PilotGroupMemberAdded), "pilotGroupMemberAdded"),
        (typeof(PilotGroupMemberRemoved), "pilotGroupMemberRemoved"),
        (typeof(PilotGroupDeleted), "pilotGroupDeleted"),
    ];
}
