// Competition cannot read people, so confirm allow-listed capturers exist first. Best effort,
// not the arbiter; the decide owns the policy's shape.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record ConfigureCapturePolicy(CompetitionId CompetitionRef, CapturePolicy Policy) : ICommand<CompetitionId>;

public sealed class ConfigureCapturePolicyHandler(IEventStore eventStore, IPeopleQuery peopleQuery, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<ConfigureCapturePolicy, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(ConfigureCapturePolicy command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        // Only an AllowList has capturers to confirm. A null list is left to the decide, which
        // rejects it as empty.
        if (command.Policy.Mode == CapturePolicyMode.AllowList && command.Policy.Capturers is { Count: > 0 } capturers)
        {
            var known = await peopleQuery.FindByIdsAsync(capturers, cancellationToken);
            var missing = capturers.Except(known.Select(p => p.Id)).ToList();
            if (missing.Count > 0)
            {
                return Result<CompetitionId>.Failure(
                    "competition.capturePolicy.unknownPerson",
                    $"No person found with id {missing[0]} — every allow-listed capturer must be a registered person.");
            }
        }

        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (_, version) = loaded.Value;
        var decision = Competition.ConfigureCapturePolicy(command.Policy, clock.GetUtcNow());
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
