// ss_tape-catalogue-on-the-wire.md WI-2. The list half of the picker source:
// every tape in the startup-loaded catalogue, served as TapeView.

using Soarscore.Application.Tapes;
using Soarscore.Domain;

namespace Soarscore.Application.Queries.Tapes;

public readonly record struct FindTapes : IQuery<IReadOnlyList<TapeView>>;

public sealed class FindTapesHandler(ITapeCatalogue catalogue)
    : IQueryHandler<FindTapes, IReadOnlyList<TapeView>>
{
    public Task<Result<IReadOnlyList<TapeView>>> HandleAsync(FindTapes query, CancellationToken cancellationToken) =>
        Task.FromResult(Result<IReadOnlyList<TapeView>>.Success(catalogue.All));
}
