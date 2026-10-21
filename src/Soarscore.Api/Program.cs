using Soarscore.Api;

await Composition.Build(args).RunAsync();

// kanban/completed/capture-a-score-steel-thread-plan.md WI-13: the marker
// WebApplicationFactory<Program> needs to host this app in-process for the
// Reqnroll acceptance suite. Top-level statements already generate an
// internal `partial class Program`; the explicit declaration below keeps it
// internal (CA1515 — the host assembly is not a library) while the
// InternalsVisibleTo entries in the csproj keep WebApplicationFactory<Program>
// in Soarscore.Acceptance.Tests compiling. Nothing about startup changes.
internal partial class Program;
