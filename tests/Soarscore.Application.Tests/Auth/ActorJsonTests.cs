// kanban/completed/event-actor-attribution.md §"The actor header contract",
// WI-2 — the ActorJson wire-form tests: every kind round-trips, null fields are
// omitted, an unlinked person and a machine stay distinct, and null/garbage
// reads back as null.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class ActorJsonTests
{
    [Fact]
    public void Header_key_is_the_documented_constant()
    {
        ActorJson.HeaderKey.Should().Be("soarscore.actor");
    }

    [Fact]
    public void Every_kind_round_trips()
    {
        var person = PersonId.New();
        Actor[] actors =
        [
            Actor.Anonymous,
            Actor.System,
            Actor.Machine("client-1"),
            Actor.ForPerson(person, "google-oauth2", "sub-1"),
        ];

        foreach (var actor in actors)
        {
            ActorJson.TryParse(ActorJson.Serialize(actor)).Should().Be(actor);
        }
    }

    [Fact]
    public void Null_fields_are_omitted()
    {
        // System and anonymous have no identifiers at all, so only the kind is
        // on the wire.
        ActorJson.Serialize(Actor.Anonymous).Should().Be("{\"kind\":\"anonymous\"}");
        ActorJson.Serialize(Actor.System).Should().Be("{\"kind\":\"system\"}");

        // An authenticated-but-unlinked person has a provider and subject but
        // no personId.
        var unlinked = Actor.ForPerson(null, "auth0", "sub-1");
        ActorJson.Serialize(unlinked).Should().Be("{\"kind\":\"person\",\"provider\":\"auth0\",\"subject\":\"sub-1\"}");
    }

    [Fact]
    public void An_unlinked_person_and_a_machine_are_distinct()
    {
        var unlinked = Actor.ForPerson(null, "auth0", "sub-1");
        var machine = Actor.Machine("sub-1");

        var parsedUnlinked = ActorJson.TryParse(ActorJson.Serialize(unlinked));
        var parsedMachine = ActorJson.TryParse(ActorJson.Serialize(machine));

        parsedUnlinked.Should().Be(unlinked);
        parsedMachine.Should().Be(machine);
        parsedUnlinked.Should().NotBe(parsedMachine);
        parsedUnlinked!.Kind.Should().Be(ActorKind.Person);
        parsedMachine!.Kind.Should().Be(ActorKind.Machine);
    }

    [Fact]
    public void System_and_anonymous_carry_no_identifiers()
    {
        foreach (var actor in new[] { Actor.Anonymous, Actor.System })
        {
            actor.PersonId.Should().BeNull();
            actor.Provider.Should().BeNull();
            actor.Subject.Should().BeNull();
        }

        Actor.Anonymous.Kind.Should().Be(ActorKind.Anonymous);
        Actor.System.Kind.Should().Be(ActorKind.System);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("123")]
    [InlineData("{\"kind\":\"nonsense\"}")]
    [InlineData("{\"kind\":\"999\"}")]
    [InlineData("{\"kind\":\"person\",\"personId\":123}")]
    [InlineData("{\"kind\":\"person\",\"personId\":\"not-a-guid\"}")]
    public void Null_or_garbage_parses_to_null(string? value)
    {
        ActorJson.TryParse(value).Should().BeNull();
    }
}
