// ss_tape-catalogue-on-the-wire.md WI-2. The single-get half (the picker's
// detail pane): one tape by file stem — the stable, URL-safe key. Display
// names carry spaces and casing and are never keys. An unknown key is a
// not-found refusal: no guess, no fallback.

using Soarscore.Application.Tapes;
using Soarscore.Domain;

namespace Soarscore.Application.Queries.Tapes;

public readonly record struct GetTape(string Key) : IQuery<TapeView>;

public sealed class GetTapeHandler(ITapeCatalogue catalogue)
    : IQueryHandler<GetTape, TapeView>
{
    public Task<Result<TapeView>> HandleAsync(GetTape query, CancellationToken cancellationToken)
    {
        var tape = catalogue.Find(query.Key);
        return Task.FromResult(tape is null
            ? Result<TapeView>.Failure("tape.notFound", $"No tape '{query.Key}' in the catalogue.")
            : Result<TapeView>.Success(tape));
    }
}
