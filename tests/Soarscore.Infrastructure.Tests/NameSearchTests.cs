// Pilot-name search is case-insensitive on every backend; the stores' own Contains
// is case-sensitive. Accent and culture folding are deliberately not asserted.

using AwesomeAssertions;
using Soarscore.Application;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Infrastructure.Tests;

public abstract class NameSearchTests<TFixture>(TFixture fixture) : IClassFixture<TFixture>
    where TFixture : class, IStoreFixture
{
    private static readonly DateTimeOffset At = new(2026, 8, 5, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Person_name_search_is_case_insensitive_and_matches_a_substring()
    {
        // A name whose casing is mixed in a way no query below reproduces, so a
        // match can only come from folding case rather than from luck.
        var id = PersonId.New();
        await fixture.EventStore.AppendAsync(
            id.Value,
            ExpectedVersion.NoStream, TestActor.Value,
            [new PersonRegistered(id, "Amelia EARhart", new ContactDetails { Email = "amelia@name-search.test" }, null, At)],
            TestContext.Current.CancellationToken);

        foreach (var term in new[] { "EARhart", "earhart", "EARHART", "Amelia", "amelia ear" })
        {
            var found = await fixture.PeopleQuery.SearchByNameAsync(term, TestContext.Current.CancellationToken);
            found.Select(p => p.Id).Should().Contain(id, $"searching for '{term}' should find 'Amelia EARhart'");
        }
    }

    [Fact]
    public async Task Person_name_search_still_excludes_a_name_that_does_not_contain_the_term()
    {
        var id = PersonId.New();
        await fixture.EventStore.AppendAsync(
            id.Value,
            ExpectedVersion.NoStream, TestActor.Value,
            [new PersonRegistered(id, "Jean Batten", new ContactDetails { Email = "jean@name-search.test" }, null, At)],
            TestContext.Current.CancellationToken);

        // Case-insensitivity must not have widened into matching anything: these
        // share letters with the name but are not substrings of it.
        foreach (var term in new[] { "battan", "jeanbatten", "zzz" })
        {
            var found = await fixture.PeopleQuery.SearchByNameAsync(term, TestContext.Current.CancellationToken);
            found.Select(p => p.Id).Should().NotContain(id, $"searching for '{term}' should not find 'Jean Batten'");
        }
    }
}

[Trait("Category", "Storage")]
public sealed class PostgresNameSearchTests(PostgresFixture fixture) : NameSearchTests<PostgresFixture>(fixture);

public sealed class SqliteNameSearchTests(SqliteFixture fixture) : NameSearchTests<SqliteFixture>(fixture);
