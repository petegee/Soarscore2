// authentication-and-authorisation.md WI-7 (D12). An organiser binds any
// external identity — an interactive provider account, or a client-credentials
// client id — to an existing person: the machine-actor provisioning path
// ("the machine is just a person"), the pre-provisioning path for humans
// (the account exists before its owner ever signs in), and later account
// recovery. The plain RenamePerson read→fold→decide→append template; blank
// provider/subject is the domain decide's refusal (person.identity.blank) —
// the handler does not pre-check, the decide is the single validator.
// Uniqueness across people stays with the store's unique index (WI-8), as
// with every IdentityLinked append.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Application.Commands.People;

public sealed record BindIdentity(PersonId PersonRef, string Provider, string Subject) : ICommand<PersonId>;

public sealed class BindIdentityHandler(IEventStore eventStore, IClock clock, ICurrentUser currentUser) : ICommandHandler<BindIdentity, PersonId>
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

        // D1 (rem_auth-test-coverage-gaps): the bind path stores the same
        // lowercase provider key the sign-in path resolves with
        // (HttpCurrentUser) — a case variant must land on the first bind's
        // unique-index key, not open a second, unresolvable row. The decide
        // normalises too; this is the boundary normalisation.
        var decision = person.LinkIdentity(NormaliseProvider(command.Provider), command.Subject, clock.UtcNow);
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

    // CA1308 is deliberate: identity links are stored and resolved as exact
    // lowercase strings on BOTH sides (HttpCurrentUser lower-cases the
    // provider part of a sub before resolving; the seeder writes
    // "mock|<slug>" lowercase). Uppercasing would break matching; no security
    // decision rests on casing.
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase",
        Justification = "Identity provider names are stored and matched lowercase on both write and read sides (identity-link resolution is exact-string); uppercasing would break matching.")]
    private static string NormaliseProvider(string provider) => provider.ToLowerInvariant();
}
