// Creation only: limits, validate, hash (the identity), then append with NoStream. Identical
// content already published (eventStore.streamAlreadyExists) succeeds as a no-op.

using Soarscore.Application.Auth;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Domain;
using Soarscore.Domain.PublishedClassDefinition;

namespace Soarscore.Application.Commands.CompetitionClasses;

public sealed record PublishClassDefinition(ClassDefinition Definition) : ICommand<string>;

public sealed class PublishClassDefinitionHandler(IEventStore eventStore, TimeProvider clock, ICurrentUser currentUser) : ICommandHandler<PublishClassDefinition, string>
{
    public async Task<Result<string>> HandleAsync(PublishClassDefinition command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var limitDefects = ClassDefinitionIngestion.CheckLimits(command.Definition);
        if (limitDefects.Count > 0)
        {
            return Result<string>.Failure("class-definition.ingestion.limitsExceeded", "The definition exceeds one or more ingestion limits.", limitDefects);
        }

        var defects = ClassDefinitionValidation.Validate(command.Definition);
        if (defects.Count > 0)
        {
            return Result<string>.Failure("class-definition.invalid", "The definition failed one or more adoption checks.", defects);
        }

        var hash = ClassDefinitionHashing.ComputeContentHash(command.Definition);
        var streamId = ClassDefinitionStreamId.From(hash);
        var published = new ClassDefinitionPublished(hash, command.Definition, clock.GetUtcNow());

        var append = await eventStore.AppendAsync(streamId, ExpectedVersion.NoStream, currentUser.Actor, [published], cancellationToken);
        if (append.IsSuccess || append.Code == "eventStore.streamAlreadyExists")
        {
            return Result<string>.Success(hash);
        }

        return Result<string>.Failure(append.Code!, append.Message!, append.Defects);
    }
}
