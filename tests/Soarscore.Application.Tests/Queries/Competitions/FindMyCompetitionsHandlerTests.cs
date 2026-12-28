// The "my competitions" read against fakes: the caller's registrations and nobody else's,
// withdrawals flagged, ordered by competition reference.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Tests.Auth;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class FindMyCompetitionsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);

    private sealed record Registration(bool Registered, bool Withdrawn);

    private static readonly Gen<Registration> GenRegistration = Gen.Bool.Select(Gen.Bool, (r, w) => new Registration(r, w));

    private static readonly Gen<(Registration Mine, Registration Theirs)[]> GenField =
        GenRegistration.Select(GenRegistration).Array[0, 16];

    [Fact]
    public async Task A_caller_with_no_linked_person_gets_an_empty_list_without_touching_the_store()
    {
        // The handler is given no store at all, so any read would fail the test.
        var handler = new FindMyCompetitionsHandler(new FakeCurrentUser(IsAuthenticated: true), null!);

        var result = await handler.HandleAsync(new FindMyCompetitions(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    // Invariants: exactly one row per competition the caller's person is registered in, flagged
    // withdrawn exactly when withdrawn, with their competitor reference, ordered by competition reference.
    [Fact]
    public async Task The_list_is_exactly_the_callers_registrations_in_competition_reference_order() =>
        await GenField.SampleAsync(async field =>
        {
            var caller = PersonId.New();
            var other = PersonId.New();
            var store = new FakeCompetitionsQuery();

            var expected = field.Select(registrations =>
            {
                var competition = CompetitionId.New();
                Seed(store, competition, other, registrations.Theirs);
                var competitor = Seed(store, competition, caller, registrations.Mine);
                return competitor is { } id ? new MyCompetition(competition, id, registrations.Mine.Withdrawn) : null;
            }).OfType<MyCompetition>().OrderBy(row => row.CompetitionRef.Value).ToList();

            (await ListAsync(store, caller)).Should().Equal(expected);
        });

    // Invariant: the list is the same whatever roles the caller holds.
    [Fact]
    public async Task The_list_does_not_depend_on_the_callers_roles()
    {
        var caller = PersonId.New();
        var store = new FakeCompetitionsQuery();
        Seed(store, CompetitionId.New(), caller, new Registration(true, false));

        var roleless = await ListAsync(store, new FakeCurrentUser(IsAuthenticated: true, PersonId: caller));
        var organiser = await ListAsync(
            store,
            new FakeCurrentUser(IsAuthenticated: true, PersonId: caller, HeldRoles: [PersonRole.Organiser, PersonRole.Competitor]));

        roleless.Should().ContainSingle();
        organiser.Should().Equal(roleless);
    }

    private static CompetitorId? Seed(FakeCompetitionsQuery store, CompetitionId competition, PersonId person, Registration registration)
    {
        if (!registration.Registered)
        {
            return null;
        }

        var competitor = CompetitorId.New();
        store.SeedCompetitor(competition, person, new CompetitorLookup(competitor, registration.Withdrawn ? Now : null));
        return competitor;
    }

    private static Task<IReadOnlyList<MyCompetition>> ListAsync(FakeCompetitionsQuery store, PersonId caller) =>
        ListAsync(store, new FakeCurrentUser(IsAuthenticated: true, PersonId: caller));

    private static async Task<IReadOnlyList<MyCompetition>> ListAsync(FakeCompetitionsQuery store, FakeCurrentUser caller)
    {
        var handler = new FindMyCompetitionsHandler(caller, store);
        var result = await handler.HandleAsync(new FindMyCompetitions(), TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }
}
