// The shared test actor: every append states one explicitly, since the port has no default.

using Soarscore.Application.Auth;
using Soarscore.Domain.People;

namespace Soarscore.Application.Tests;

internal static class TestActor
{
    public static Actor Value { get; } = Actor.ForPerson(PersonId.New(), "test", "test");

    // For handler construction where the test does not assert actor behaviour.
    public static ICurrentUser CurrentUser { get; } = new SystemCurrentUser();
}
