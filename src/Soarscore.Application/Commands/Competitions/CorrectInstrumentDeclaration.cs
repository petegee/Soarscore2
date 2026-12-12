// Replaces the declared instrument set whole, retroactive by re-derivation. Reason is part of
// the record, so the decide validates it; By is checked here.

using System.Collections.Immutable;
using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record CorrectInstrumentDeclaration(
    CompetitionId CompetitionRef,
    ImmutableArray<DeclaredInstrument> Instruments,
    string Reason,
    string By) : ICommand<CompetitionId>;

public sealed class CorrectInstrumentDeclarationHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<CorrectInstrumentDeclaration, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(CorrectInstrumentDeclaration command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        if (string.IsNullOrWhiteSpace(command.By))
        {
            return Result<CompetitionId>.Failure(
                "competition.instruments.byRequired", "By is required — a self-declared CD name, not an authorisation claim.");
        }

        var (competition, version) = loaded.Value;

        var decision = competition.CorrectInstrumentDeclaration(
            command.Instruments, command.Reason, command.By, clock.GetUtcNow());
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(
            command.CompetitionRef.Value, ExpectedVersion.Exact(version), currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(command.CompetitionRef);
    }
}
