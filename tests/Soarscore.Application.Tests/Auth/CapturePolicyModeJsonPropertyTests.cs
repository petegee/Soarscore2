// Property test — the fail-closed read of a stored capture-policy
// configuration: a mode string the model does not recognise reads as the
// organisers-only default, mode-agnostically, so a stored configuration can
// neither make a competition stream unreadable nor read as an open mode. The
// stored bytes are built by writing a real CapturePolicyConfigured payload and
// overwriting its mode string, so the read side sees stored JSON exactly as a
// pre-existing store holds it. The generated mode names are strings — the
// removed open mode's name in two casings, and a name that never existed —
// never enum members, so the property reads what the store holds and not what
// the type can express, and no name is special-cased: whatever the bytes say,
// if the model does not recognise it the read lands on the safe default.

using System.Text.Json;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using FakeServiceProvider = Soarscore.Application.Tests.Common.Competitions.FakeServiceProvider;

namespace Soarscore.Application.Tests.Auth;

public class CapturePolicyModeJsonPropertyTests
{
    private static readonly DateTimeOffset At = new(2026, 9, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly ClassDefinition SampleDefinition = SeedF3J.Definition;

    private static readonly CompetitionId CompetitionRef = CompetitionId.New();

    private static readonly CapturePolicyPolicy Policy = new();

    // A linked person the policy's own arms never name: no organiser role, no
    // competitor standing, on no allow-list — the principal whose denial is
    // what "evaluates as organisers-only" means.
    private static readonly ICurrentUser MerelyRegistered =
        new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), Provider: "mock", Subject: "merely-registered");

    [Fact]
    public void A_stored_capture_policy_configuration_whose_mode_the_model_does_not_recognise_reads_fail_closed()
    {
        var coverage = new Coverage();

        (from modeName in Gen.OneOf(
            Gen.Const("AnyRegisteredPerson"), Gen.Const("anyRegisteredPerson"), Gen.Const("ModeThatNeverExisted"))
         from capturerCount in Gen.Int[0, 2]
         select (modeName, capturerCount))
        .Sample(t => AssertFailClosedRead(t.modeName, Capturers(t.capturerCount), coverage), iter: 90);

        coverage.RequireReached("caseExact", "caseInsensitive", "unknownToken", "capturersEmpty", "capturersNamed");
    }

    private static void AssertFailClosedRead(string modeName, PersonId[] capturers, Coverage coverage)
    {
        coverage.Hit(modeName switch
        {
            "AnyRegisteredPerson" => "caseExact",
            "anyRegisteredPerson" => "caseInsensitive",
            _ => "unknownToken",
        });
        coverage.Hit(capturers.Length == 0 ? "capturersEmpty" : "capturersNamed");

        CompetitionEvent @event = new CapturePolicyConfigured(
            new CapturePolicy(CapturePolicyMode.OrganisersOnly, capturers), At);
        var stored = JsonSerializer.SerializeToNode(@event, SoarscoreEventJson.Options)!;
        stored["policy"]!["mode"] = modeName;

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(stored.ToJsonString(), SoarscoreEventJson.Options);

        // The stream stays readable: the stored configuration deserialises as
        // its event, and what reads back is the organisers-only default.
        var configured = reread.Should().BeOfType<CapturePolicyConfigured>().Subject;
        configured.Policy.Mode.Should().Be(
            CapturePolicyMode.OrganisersOnly,
            "a mode string the model does not recognise reads fail-closed, never as an open mode");

        // The fold agrees: applying the read-back event lands the same
        // fail-closed policy on the competition.
        var folded = SampleCompetition().Apply(configured);
        folded.CapturePolicy!.Mode.Should().Be(CapturePolicyMode.OrganisersOnly);

        // And it evaluates as organisers-only: the principal the policy does
        // not otherwise speak for is denied, as under the default.
        var outcome = Policy.AuthorizeAsync(
            new OpenEntry(CompetitionRef, 0, 1, 1, GroupId.New(), CompetitorId.New()),
            MerelyRegistered,
            ServicesWith(configured.Policy),
            TestContext.Current.CancellationToken).GetAwaiter().GetResult();

        outcome.Allowed.Should().BeFalse("the fail-closed default reserves score entry for organisers");
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    private static PersonId[] Capturers(int count) =>
        [.. Enumerable.Range(0, count).Select(_ => PersonId.New())];

    private static Competition SampleCompetition() =>
        Competition.Create(new CompetitionCreated(
            CompetitionRef, "Club Champs 2026", "Auckland",
            new DateOnly(2026, 9, 15), new DateOnly(2026, 9, 16),
            "1.0.0",
            new AdoptedRules
            {
                Definition = SampleDefinition,
                SourceClassId = "content-hash-abc123",
                SourceVersion = SampleDefinition.Version,
                AdoptedAt = At,
            },
            At));

    private static FakeServiceProvider ServicesWith(CapturePolicy policy)
    {
        var competitions = new FakeCompetitionsQuery();
        competitions.SeedCapturePolicy(CompetitionRef, policy);
        return new FakeServiceProvider(new Dictionary<Type, object> { [typeof(ICompetitionsQuery)] = competitions });
    }

    /// <summary>
    /// CsCheck 4.9.1 has no Classify: a per-run branch counter, Hit() during
    /// Sample and RequireReached() after it — the generator's arms must have
    /// been exercised, not just possible.
    /// </summary>
    private sealed class Coverage
    {
        // Sample runs its iterations in parallel: a plain HashSet corrupts
        // under concurrent Add, so the labels go in a thread-safe store.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> labels = new();

        public void Hit(string label) => this.labels.TryAdd(label, 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));
    }
}
