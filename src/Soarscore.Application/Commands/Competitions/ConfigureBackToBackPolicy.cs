// The WithdrawCompetitor template (ConfigureTeamClassification's precedent).
// By is the audit breadcrumb of who declared the policy, checked by the
// decide (configureBackToBackPolicy.byBlank). Reconfiguration is allowed —
// last-wins, the log is the audit trail.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;

namespace Soarscore.Application.Commands.Competitions;

public sealed record ConfigureBackToBackPolicy(CompetitionId CompetitionRef, bool AllowBackToBacks, string By)
    : ICommand<CompetitionId>;

public sealed class ConfigureBackToBackPolicyHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser)
    : ICommandHandler<ConfigureBackToBackPolicy, CompetitionId>
{
    public async Task<Result<CompetitionId>> HandleAsync(ConfigureBackToBackPolicy command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var loaded = await CompetitionLoader.LoadAsync(eventStore, command.CompetitionRef, cancellationToken);
        if (loaded.IsFailure)
        {
            return Result<CompetitionId>.Failure(loaded.Code!, loaded.Message!, loaded.Defects);
        }

        var (_, version) = loaded.Value;
        var decision = Competition.ConfigureBackToBackPolicy(command.AllowBackToBacks, command.By, clock.GetUtcNow());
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
