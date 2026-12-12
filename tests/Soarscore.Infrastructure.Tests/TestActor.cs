// Every test append states an explicit actor, as the port has no default.

using Soarscore.Application.Auth;
using Soarscore.Domain.People;

namespace Soarscore.Infrastructure.Tests;

internal static class TestActor
{
    public static Actor Value { get; } = Actor.ForPerson(PersonId.New(), "test", "test");

    // For handlers where the test does not assert actor behaviour.
    public static ICurrentUser CurrentUser { get; } = new SystemCurrentUser();
}
