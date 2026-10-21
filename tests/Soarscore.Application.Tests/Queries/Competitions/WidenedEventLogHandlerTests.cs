// kanban/completed/widen-audit-endpoint-to-person-and-class-streams.md:
// the person and class-definition audit reads, fake-store driven.

using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Common.CompetitionClasses;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

using EntryDoubles = Soarscore.Application.Tests.Common.Entries;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class WidenedEventLogHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 21, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Person_log_lists_events_with_actor_and_no_contact_values_in_summaries()
    {
        var id = PersonId.New();
        var store = new EntryDoubles.FakeEventStore();
        await store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value,
        [
            new PersonRegistered(id, "Tama Ropata", new ContactDetails { Email = "secret@example.org" }, null, Now),
            new RoleGranted(PersonRole.Organiser, Now),
            new IdentityLinked("auth0", "subject-123", Now),
        ], TestContext.Current.CancellationToken);

        var result = await new GetPersonEventLogHandler(store)
            .HandleAsync(new GetPersonEventLog(id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Kind.Should().Be("person");
        result.Value.Events.Select(e => e.Name).Should().Equal("personRegistered", "roleGranted", "identityLinked");
        result.Value.Events.Should().OnlyContain(e => e.Actor == TestActor.Value && e.Payload == null);
        result.Value.Events[1].Summary.Should().Be("Role Organiser granted");
        result.Value.Events.Select(e => e.Summary).Should().NotContain(s => s!.Contains("secret@") || s.Contains("subject-123"));

        var full = await new GetPersonEventLogHandler(store)
            .HandleAsync(new GetPersonEventLog(id, true), TestContext.Current.CancellationToken);
        full.Value.Events.Should().OnlyContain(e => e.Payload != null);
    }

    [Fact]
    public async Task Person_log_for_an_unknown_id_fails_with_person_notFound()
    {
        var result = await new GetPersonEventLogHandler(new EntryDoubles.FakeEventStore())
            .HandleAsync(new GetPersonEventLog(PersonId.New()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("person.notFound");
    }

    [Fact]
    public async Task Class_log_lists_publish_and_retire_with_actor()
    {
        var definition = Corpus.All[0].Definition;
        var hash = ClassDefinitionHashing.ComputeContentHash(definition);
        var store = new EntryDoubles.FakeEventStore();
        await store.AppendAsync(ClassDefinitionStreamId.From(hash), ExpectedVersion.NoStream, TestActor.Value,
        [
            new ClassDefinitionPublished(hash, definition, Now),
            new ClassDefinitionRetired("superseded", Now),
        ], TestContext.Current.CancellationToken);

        var result = await new GetClassDefinitionEventLogHandler(store)
            .HandleAsync(new GetClassDefinitionEventLog(hash), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Kind.Should().Be("classDefinition");
        result.Value.Label.Should().Be(hash);
        result.Value.Events.Select(e => e.Name).Should().Equal("classDefinitionPublished", "classDefinitionRetired");
        result.Value.Events[1].Summary.Should().Be("Class definition retired: superseded");
        result.Value.Events.Should().OnlyContain(e => e.Actor == TestActor.Value);
    }

    [Fact]
    public async Task Class_log_for_an_unknown_hash_fails_with_classDefinition_notFound()
    {
        var result = await new GetClassDefinitionEventLogHandler(new EntryDoubles.FakeEventStore())
            .HandleAsync(new GetClassDefinitionEventLog(ClassDefinitionHashing.ComputeContentHash(Corpus.All[0].Definition)), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("classDefinition.notFound");
    }
}
