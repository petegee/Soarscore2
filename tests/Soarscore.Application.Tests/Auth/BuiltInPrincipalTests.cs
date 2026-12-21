// The seeder's system principal holds every organiser power and nobody's identity; the none-mode
// principal holds nothing. Machine callers are recorded under the client-credentials provider.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class BuiltInPrincipalTests
{
    [Fact]
    public void The_system_principal_is_an_authenticated_unlinked_organiser_with_a_vouched_email()
    {
        var system = new SystemCurrentUser();

        system.IsAuthenticated.Should().BeTrue();
        system.PersonId.Should().BeNull();
        system.HasRole(PersonRole.Organiser).Should().BeTrue();
        system.HasRole(PersonRole.Competitor).Should().BeFalse();
        system.EmailVerified.Should().BeTrue();
        system.Actor.Should().Be(Actor.System);
    }

    [Fact]
    public void The_anonymous_principal_is_unauthenticated_with_no_roles_and_no_vouched_email()
    {
        var anonymous = new AnonymousCurrentUser();

        anonymous.IsAuthenticated.Should().BeFalse();
        anonymous.PersonId.Should().BeNull();
        anonymous.Roles.Should().BeEmpty();
        anonymous.EmailVerified.Should().BeFalse();
        Enum.GetValues<PersonRole>().Should().AllSatisfy(role => anonymous.HasRole(role).Should().BeFalse());
        anonymous.Actor.Should().Be(Actor.Anonymous);
    }

    [Fact]
    public void A_machine_actor_is_recorded_under_the_client_credentials_provider_with_its_client_id()
    {
        var machine = Actor.Machine("scoreboard-feed");

        machine.Kind.Should().Be(ActorKind.Machine);
        machine.Provider.Should().Be("client-credentials");
        machine.Subject.Should().Be("scoreboard-feed");
        machine.PersonId.Should().BeNull();
    }

    [Fact]
    public void A_user_info_lookup_failure_with_no_message_has_an_empty_message()
    {
        new UserInfoLookupException().Message.Should().BeEmpty();
        new UserInfoLookupException("idp down").Message.Should().Be("idp down");
    }
}
