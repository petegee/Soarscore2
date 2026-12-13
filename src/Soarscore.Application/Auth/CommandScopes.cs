// Marker interfaces giving the policies their coordinates; where a record's property name
// differs from the marker's, an explicit implementation bridges it.

using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;

namespace Soarscore.Application.Auth;

/// <summary>A command or query addressed at one person's own record — self = the acting PersonId equals <see cref="PersonRef"/>.</summary>
public interface ISelfPersonCommand
{
    PersonId PersonRef { get; }
}

/// <summary>A command scoped to one competition by its aggregate id.</summary>
public interface ICompetitionScopedCommand
{
    CompetitionId CompetitionRef { get; }
}

/// <summary>A command scoped to one entry by its stream id; the competition comes from the entry itself.</summary>
public interface IEntryScopedCommand
{
    EntryId EntryRef { get; }
}
