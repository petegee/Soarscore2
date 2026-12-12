// The real handler: its person check plus the duplicate check bound a field by registered people.
// That bound is per competition only; system-wide, competitor records exceed people.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class RegisterCompetitorPropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 9, 0, 0, TimeSpan.Zero);
    private static readonly ClassDefinition SampleDefinition = Corpus.All[0].Definition;

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = SampleDefinition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SampleDefinition.Version,
            AdoptedAt = Now,
        };

    private static CompetitionId SeedCompetition(FakeEventStore store)
    {
        var id = CompetitionId.New();
        var created = new CompetitionCreated(
            id, "Field Property Test Comp", "Nowhere", new DateOnly(2026, 3, 14), new DateOnly(2026, 3, 15),
            "1.0.0", SampleAdoptedRules(), Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [created], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return id;
    }

    private static PersonId SeedPerson(FakeEventStore store)
    {
        var id = PersonId.New();
        var registered = new PersonRegistered(id, "Pilot", new ContactDetails { Email = $"{id.Value}@example.com" }, null, Now);
        store.AppendAsync(id.Value, ExpectedVersion.NoStream, TestActor.Value, [registered], TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        return id;
    }

    private static readonly Gen<int> PoolSize = Gen.Int[1, 8];

    // Mixing seeded and bogus ids exercises both rejection codes.
    private static readonly Gen<(bool IsBogus, int Index)> Attempt =
        from isBogus in Gen.Bool
        from index in Gen.Int[0, 999]
        select (isBogus, index);

    [Fact]
    public void RegisterCompetitorHandler_never_lets_a_competition_field_exceed_its_registered_person_pool()
    {
        (from poolSize in PoolSize
         from attempts in Attempt.Array[0, 30]
         select (poolSize, attempts))
        .Sample(t =>
        {
            var store = new FakeEventStore();
            var competitionId = SeedCompetition(store);
            var pool = Enumerable.Range(0, t.poolSize).Select(_ => SeedPerson(store)).ToImmutableArray();
            var handler = new RegisterCompetitorHandler(store, new FakeClock(Now), TestActor.CurrentUser);

            foreach (var attempt in t.attempts)
            {
                var personId = attempt.IsBogus ? PersonId.New() : pool[attempt.Index % t.poolSize];

                var result = handler
                    .HandleAsync(new RegisterCompetitor(competitionId, personId), CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                if (result.IsFailure)
                {
                    result.Code.Should().BeOneOf("registerCompetitor.personNotFound", "competition.competitor.alreadyRegistered");
                    if (attempt.IsBogus)
                    {
                        // A bogus PersonId can only fail the existence check, never the duplicate check.
                        result.Code.Should().Be("registerCompetitor.personNotFound");
                    }
                    else
                    {
                        result.Code.Should().Be("competition.competitor.alreadyRegistered");
                    }
                }
                else
                {
                    attempt.IsBogus.Should().BeFalse();
                }
            }

            var events = store.Streams[competitionId.Value];
            var competition = events.Aggregate((Competition?)null, (current, e) => Competition.Apply(current, (CompetitionEvent)e))!;

            competition.Competitors.Length.Should().BeLessThanOrEqualTo(t.poolSize);
            competition.Competitors.Select(c => c.PersonRef).Should().BeSubsetOf(pool);
        });
    }
}
