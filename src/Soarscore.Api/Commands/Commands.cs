
namespace Soarscore.Api.Commands;

// CA1724: "Commands" would clash with the namespace JasperFx.CodeGeneration.Commands.
internal static partial class CommandEndpoints
{
    // Verbs, never nouns: routes are intent-based.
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
