using Soarscore.Api;

await Composition.Build(args).RunAsync();

// Lets WebApplicationFactory<Program> host the app in process for tests; kept internal
// (CA1515) and reached through InternalsVisibleTo.
internal partial class Program;
