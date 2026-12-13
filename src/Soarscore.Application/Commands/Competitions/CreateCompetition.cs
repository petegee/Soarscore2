// Folds the published class definition to copy it into AdoptedRules. A cross-aggregate read,
// not a read-check-write on Competition's invariants.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.Competitions;

public sealed record CreateCompetition(
    string Name,
    string Location,
    DateOnly StartDate,
    DateOnly EndDate,
    string ClassContentHash) : ICommand<CompetitionId>;

public sealed class CreateCompetitionHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<CreateCompetition, CompetitionId>
{
    private const string EvaluatorVersion = "1";

    public async Task<Result<CompetitionId>> HandleAsync(CreateCompetition command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var classStreamId = ClassDefinitionStreamId.From(command.ClassContentHash);
        var read = await eventStore.ReadStreamAsync(classStreamId, 0, cancellationToken);
        if (read.IsFailure)
        {
            return Result<CompetitionId>.Failure(
                "createCompetition.classDefinitionNotFound",
                $"No class definition found with content hash {command.ClassContentHash}.");
        }

        var events = read.Value.Select(r => r.Event).ToList();
        if (events.Count == 0)
        {
            return Result<CompetitionId>.Failure(
                "createCompetition.classDefinitionNotFound",
                $"No class definition found with content hash {command.ClassContentHash}.");
        }

        var folded = events.Aggregate(
            (PublishedClassDefinition?)null,
            (current, e) => PublishedClassDefinition.Apply(current, (ClassDefinitionEvent)e));
        if (folded is null)
        {
            return Result<CompetitionId>.Failure(
                "createCompetition.classDefinitionNotFound",
                $"No class definition found with content hash {command.ClassContentHash}.");
        }

        if (folded.RetiredAt is not null)
        {
            return Result<CompetitionId>.Failure(
                "createCompetition.classDefinitionRetired",
                $"Class definition {command.ClassContentHash} has been retired.");
        }

        var id = CompetitionId.New();
        var adoptedRules = new AdoptedRules
        {
            Definition = folded.Definition,
            SourceClassId = folded.ContentHash,
            SourceVersion = folded.Definition.Version,
            AdoptedAt = clock.GetUtcNow(),
        };

        var decision = Competition.Decide(
            id, command.Name, command.Location, command.StartDate, command.EndDate, EvaluatorVersion, adoptedRules, clock.GetUtcNow(), currentUser.PersonId);
        if (decision.IsFailure)
        {
            return Result<CompetitionId>.Failure(decision.Code!, decision.Message!, decision.Defects);
        }

        var append = await eventStore.AppendAsync(id.Value, ExpectedVersion.NoStream, currentUser.Actor, [decision.Value], cancellationToken);
        return append.IsFailure
            ? Result<CompetitionId>.Failure(append.Code!, append.Message!, append.Defects)
            : Result<CompetitionId>.Success(id);
    }
}
