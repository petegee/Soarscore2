namespace Soarscore.Domain.PublishedClassDefinition;

public sealed partial record ClassDefinition
{
    /// <summary>
    /// The task with this code, or null. A task-round's TaskRef is the task's
    /// Code, the only stable handle to it: the runtime phase ordinal and the
    /// definition's phase index are unrelated numbering schemes, so the scan
    /// covers every phase.
    /// </summary>
    public TaskDefinition? FindTask(string code) =>
        Phases.SelectMany(p => p.Tasks).FirstOrDefault(t => t.Code == code);

    /// <summary>The task with this code; throws when the definition declares none.</summary>
    public TaskDefinition GetTask(string code) =>
        FindTask(code) ?? throw new InvalidOperationException($"The class definition declares no task '{code}'.");
}
