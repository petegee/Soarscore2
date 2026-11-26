using Xunit;

namespace Soarscore.Acceptance.Tests.Support;

/// <summary>
/// Serialises test classes that set process-wide environment variables or
/// build a host that reads them, so one class's temporary auth settings never
/// reach another's host.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ProcessEnvironmentGroup
{
    public const string Name = "Process environment";
}
