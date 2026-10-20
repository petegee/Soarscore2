// CA1014 ("Mark assemblies with CLSCompliant") is reported for every Soarscore
// assembly when analyzer warnings are surfaced rather than escalated to errors
// (the escalated build disables the rule rather than satisfying it, so the
// normal build never shows it). The rule asks for a decision, not for
// compliance: an assembly that carries no CLSCompliant attribute makes no
// claim either way.
//
// Soarscore is a club-level application (LADR-0003, "Build discipline"), not a
// library consumed from other CLS languages, so it makes no cross-language
// interop claim. CLSCompliant(false) states that deliberately, rather than
// leaving the attribute off and leaving the question open.
//
// The attribute is per-assembly, and the decision is the same for all of them,
// so it lives in one file that Directory.Build.props compiles into every
// project. Domain, Application and Api would in fact pass CLSCompliant(true)
// today (verified with the compiler); Infrastructure would not, because
// Marten/JasperFx types appear in its public signatures.

[assembly: System.CLSCompliant(false)]
