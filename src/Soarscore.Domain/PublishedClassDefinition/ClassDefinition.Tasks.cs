namespace Soarscore.Domain.PublishedClassDefinition;

public sealed partial record ClassDefinition
{
    /// <summary>The task with this code, or null. Scans every phase, because runtime phase
    /// ordinals and definition phase indexes are unrelated.</summary>
    public TaskDefinition? FindTask(string code) =>
        Phases.SelectMany(p => p.Tasks).FirstOrDefault(t => t.Code == code);

    /// <summary>The task with this code; throws when the definition declares none.</summary>
    public TaskDefinition GetTask(string code) =>
        FindTask(code) ?? throw new InvalidOperationException($"The class definition declares no task '{code}'.");
}
