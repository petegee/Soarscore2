// An organiser binds an external identity (account or machine client id) to a person. The
// decide validates; the store's unique index enforces uniqueness.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

public sealed record BindIdentity(PersonId PersonRef, string Provider, string Subject) : ICommand<PersonId>;

public sealed class BindIdentityHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<BindIdentity, PersonId>
{
    public async Task<Result<PersonId>> HandleAsync(BindIdentity command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await PersonLoader.LoadAsync(eventStore, command.PersonRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<PersonId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (person, version) = loaded.Value;

        // Same lowercase provider key as sign-in resolves with, so a case variant cannot open a
        // second, unresolvable row.
        var decision = person.LinkIdentity(NormaliseProvider(command.Provider), command.Subject, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<PersonId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.PersonRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<PersonId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<PersonId>.Success(command.PersonRef);
    }

    // CA1308: identity links are stored and matched as lowercase on both sides.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Identity provider names are stored and matched lowercase on both write and read sides (identity-link resolution is exact-string); uppercasing would break matching.")]
    private static string NormaliseProvider(string provider) => provider.ToLowerInvariant();
}
