// An email is one value whatever its letter case: registering, changing to,
// signing in with and looking up an address all treat Tama.Smith@Gmail.com and
// tama.smith@gmail.com as the same address. Run against the real unique index
// and read model on every backend.
//
// The generators vary the casing of every ASCII letter in a tagged address; the
// tag keeps each sample's people apart in the store the whole class shares.
// A re-casing of E is E with any subset of its letters case-flipped.

using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class PersonEmailCaseEventStoreTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private const string Duplicate = "eventStore.uniqueConstraintViolation";

    private const int Iterations = 15;

    private static readonly Gen<string> Letters =
        Gen.Char["abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ"].Array[3, 8].Select(chars => new string(chars));

    private static readonly Gen<int> FlipMask = Gen.Int[0, int.MaxValue];

    private static string Tagged(string letters, Guid tag) => $"{letters}.{tag:N}@example.test";

    private static string Recased(string email, int mask) =>
        string.Concat(email.Select((c, index) => char.IsAsciiLetter(c) && ((mask >> (index % 31)) & 1) == 1 ? Flip(c) : c));

    private static char Flip(char c) =>
        char.IsAsciiLetterUpper(c) ? char.ToLower(c, CultureInfo.InvariantCulture) : char.ToUpper(c, CultureInfo.InvariantCulture);

    private sealed record SignInUser(string Provider, string Subject, string Email, string? Name) : ICurrentUser
    {
        public bool IsAuthenticated => true;

        public bool EmailVerified => true;

        public PersonId? PersonId => null;

        public IReadOnlyList<PersonRole> Roles => [];

        public bool HasRole(PersonRole role) => false;

        public Actor Actor => Actor.ForPerson(null, Provider, Subject);
    }

    private RegisterPersonHandler RegisterHandler => new(fixture.EventStore, new SystemClock(), TestActor.CurrentUser);

    private ChangePersonContactDetailsHandler ChangeHandler => new(fixture.EventStore, new SystemClock(), TestActor.CurrentUser);

    private Task<Result<PersonId>> RegisterAsync(string name, string email) =>
        RegisterHandler.HandleAsync(new RegisterPerson(name, new ContactDetails { Email = email }, null), TestContext.Current.CancellationToken);

    private Task<Result<PersonId>> ChangeEmailAsync(PersonId id, string email) =>
        ChangeHandler.HandleAsync(new ChangePersonContactDetails(id, new ContactDetails { Email = email }), TestContext.Current.CancellationToken);

    private Task<Result<LinkSignInResult>> SignInAsync(string email, string name) =>
        new LinkSignInHandler(
            fixture.EventStore,
            fixture.PeopleQuery,
            new SignInUser("auth0", $"sub-{Guid.NewGuid():N}", email, name),
            new SystemClock(),
            new AuthBootstrap([])).HandleAsync(new LinkSignIn(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Registering_an_email_then_any_re_casing_of_it_is_refused_as_a_duplicate()
    {
        await Gen.Select(Letters, FlipMask).SampleAsync(
            async t =>
            {
                var email = Tagged(t.Item1, Guid.NewGuid());
                (await RegisterAsync("First", email)).IsSuccess.Should().BeTrue();

                var again = await RegisterAsync("Second", Recased(email, t.Item2));

                again.IsFailure.Should().BeTrue($"{Recased(email, t.Item2)} is the same address as {email}");
                again.Code.Should().Be(Duplicate);
            },
            iter: Iterations);
    }

    [Fact]
    public async Task Changing_contact_details_to_a_re_casing_of_another_persons_email_is_refused_as_a_duplicate()
    {
        await Gen.Select(Letters, FlipMask).SampleAsync(
            async t =>
            {
                var owned = Tagged(t.Item1, Guid.NewGuid());
                (await RegisterAsync("Owner", owned)).IsSuccess.Should().BeTrue();
                var other = await RegisterAsync("Other", Tagged(t.Item1, Guid.NewGuid()));
                other.IsSuccess.Should().BeTrue();

                var change = await ChangeEmailAsync(other.Value, Recased(owned, t.Item2));

                change.IsFailure.Should().BeTrue($"{Recased(owned, t.Item2)} is the same address as {owned}");
                change.Code.Should().Be(Duplicate);
            },
            iter: Iterations);
    }

    [Fact]
    public async Task FindByEmail_finds_a_person_whatever_the_casing_of_the_argument()
    {
        await Gen.Select(Letters, FlipMask).SampleAsync(
            async t =>
            {
                var email = Tagged(t.Item1, Guid.NewGuid());
                var registered = await RegisterAsync("Findable", email);
                registered.IsSuccess.Should().BeTrue();

                var found = await fixture.PeopleQuery.FindByEmailAsync(Recased(email, t.Item2), TestContext.Current.CancellationToken);

                found.Should().NotBeNull($"{Recased(email, t.Item2)} is the same address as {email}");
                found.Id.Should().Be(registered.Value);
            },
            iter: Iterations);
    }

    private enum Step
    {
        Register,
        Change,
        SignIn,
    }

    private readonly record struct Move(Step Step, int Person, int Address, int Mask);

    [Fact]
    public async Task No_two_people_in_the_read_model_share_an_email_ignoring_case_after_any_sequence_of_commands()
    {
        var move = Gen.Select(Gen.Enum<Step>(), Gen.Int[0, 3], Gen.Int[0, 2], FlipMask, (step, person, address, mask) => new Move(step, person, address, mask));

        await move.List[1, 10].SampleAsync(
            async moves =>
            {
                var tag = Guid.NewGuid().ToString("N");
                var addresses = Enumerable.Range(0, 3).Select(i => Tagged($"Pilot{i}", Guid.NewGuid())).ToList();
                var people = new List<PersonId>();

                foreach (var m in moves)
                {
                    var email = Recased(addresses[m.Address], m.Mask);
                    switch (m.Step)
                    {
                        case Step.Register:
                            var registered = await RegisterAsync($"{tag} registered", email);
                            if (registered.IsSuccess)
                            {
                                people.Add(registered.Value);
                            }

                            break;
                        case Step.Change when people.Count > 0:
                            await ChangeEmailAsync(people[m.Person % people.Count], email);
                            break;
                        case Step.SignIn:
                            var signedIn = await SignInAsync(email, $"{tag} signed in");
                            if (signedIn.IsSuccess)
                            {
                                people.Add(signedIn.Value.PersonId);
                            }

                            break;
                        default:
                            break;
                    }
                }

                var stored = await fixture.PeopleQuery.SearchByNameAsync(tag, TestContext.Current.CancellationToken);

                stored.GroupBy(p => p.Email, StringComparer.OrdinalIgnoreCase)
                    .Where(group => group.Count() > 1)
                    .Should().BeEmpty("no two people may hold emails equal ignoring case");
            },
            iter: Iterations);
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresPersonEmailCaseEventStoreTests(PostgresFixture fixture) : PersonEmailCaseEventStoreTests<PostgresFixture>(fixture);

public sealed class SqlitePersonEmailCaseEventStoreTests(SqliteFixture fixture) : PersonEmailCaseEventStoreTests<SqliteFixture>(fixture);
