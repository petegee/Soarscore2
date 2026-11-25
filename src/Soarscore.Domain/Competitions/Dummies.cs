namespace Soarscore.Domain.Competitions;

/// <summary>Whether the draw makes up its one short group with dummies, and who flies them.</summary>
public enum DummySetting { Off, Drawn, Open }

/// <summary>A placeholder slot in a group: a label ("Dummy A") and, when the draw picked one, the pilot who flies it.</summary>
public sealed record DummySlot(string Label, CompetitorId? Flyer = null);

/// <summary>The draw's dummy inputs: the setting and each pilot's count of dummies the Contest Director filled earlier.</summary>
public sealed record DummyDraw(DummySetting Setting, IReadOnlyDictionary<CompetitorId, int> FilledCounts);
