
namespace Soarscore.Api.Commands;

// CA1724: the type was named `Commands`, clashing with the external namespace
// JasperFx.CodeGeneration.Commands; the verb-named extension method
// (MapCommands) is the actual surface, so the type now names its role.
internal static partial class CommandEndpoints
{
    // Verbs, never nouns (high-level-architecture.md "intent-based").
    public static WebApplication MapCommands(this WebApplication app)
    {
        app.MapIdentityCommands();
        app.MapClassDefinitionCommands();
        app.MapCompetitionCommands();
        app.MapScoringTeamCommands();
        app.MapEntryCommands();
        app.MapPilotGroupCommands();
        return app;
    }
}
