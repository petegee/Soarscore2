// The competitions the caller is a competitor in. The person comes from the principal, never
// from request JSON, so there is nothing to spoof.

using Soarscore.Application.Auth;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Queries.Competitions;

public sealed record FindMyCompetitions : IQuery<IReadOnlyList<MyCompetition>>;

/// <summary>One competition the caller is registered in, and the competitor they are there.</summary>
public sealed record MyCompetition(CompetitionId CompetitionRef, CompetitorId CompetitorRef, bool Withdrawn);

public sealed class FindMyCompetitionsHandler(ICurrentUser currentUser, ICompetitionsQuery competitionsQuery)
    : IQueryHandler<FindMyCompetitions, IReadOnlyList<MyCompetition>>
{
    public async Task<Result<IReadOnlyList<MyCompetition>>> HandleAsync(
        FindMyCompetitions query, CancellationToken cancellationToken)
    {
        // No PersonId (unlinked) competes nowhere: an empty list, no store contact.
        if (currentUser.PersonId is not { } person)
        {
            return Result<IReadOnlyList<MyCompetition>>.Success([]);
        }

        var rows = await competitionsQuery.FindCompetitorRowsForPersonAsync(person, cancellationToken);

        // Sorted here because the stores return rows in different orders.
        return Result<IReadOnlyList<MyCompetition>>.Success(
        [
            .. rows.OrderBy(r => r.CompetitionRef.Value)
                .Select(r => new MyCompetition(r.CompetitionRef, r.Id, r.WithdrawnAt is not null)),
        ]);
    }
}
