// The shared test actor — kanban/completed/event-actor-attribution.md WI-3.
// Every test append states an explicit actor (the port has no default); a
// fixed person keeps the value meaningful and stable without asserting on it,
// which is WI-4's read-side job.

using Soarscore.Application.Auth;
using Soarscore.Domain.People;

namespace Soarscore.Application.Tests;

internal static class TestActor
{
    public static Actor Value { get; } = Actor.ForPerson(PersonId.New(), "test", "test");

    // For handler construction where the test does not assert actor behaviour
    // (WI-4 owns read-back assertions). A shared instance keeps the ~275
    // constructor call sites uniform.
    public static ICurrentUser CurrentUser { get; } = new SystemCurrentUser();
}
