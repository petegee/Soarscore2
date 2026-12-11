// Property tests — the capture policy's two "nobody" invariants, over the
// real CapturePolicyPolicy with hand-written fakes (the
// CapturePolicyPolicyTests shape, generated):
//
//   **The allowed space.** For every mode the model can express, every
//   principal shape and every capture command shape: an allowed capturer is
//   always an organiser (the system actor rides the Organiser role), a live
//   competitor — own entry only under OwnEntryOnly — or a named allow-list
//   member. The generator ranges over every CapturePolicyMode member, so the
//   enum's member set is the specification: while a mode outside the surviving
//   four can bind, the property fails, because that mode allows principals
//   none of the named classes cover.
//
//   **The unlinked deny (D10 step 4).** A signed-in identity linked to no
//   person is denied under every mode the model can hold, before any
//   competitor lookup — pinned with a lookup that throws, so a reordered
//   step-4 fails the test outright rather than reading as "holds no
//   competitor". Paired with the merely-registered person: a linked identity
//   holding no competitor here and named on no list is the other nobody —
//   denied under every mode, never guessed at.

using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using FakeServiceProvider = Soarscore.Application.Tests.Common.Competitions.FakeServiceProvider;

namespace Soarscore.Application.Tests.Auth;

public class CapturePolicyPolicyPropertyTests
{
    private static readonly CompetitionId Competition = CompetitionId.New();
    private static readonly PersonId OrganiserPerson = PersonId.New();
    private static readonly PersonId CompetitorPerson = PersonId.New();
    private static readonly PersonId ListOwner = PersonId.New();
    private static readonly CompetitorId OwnCompetitor = CompetitorId.New();
    private static readonly CompetitorId OtherCompetitor = CompetitorId.New();
    private static readonly EntryId OwnRowEntry = EntryId.New();
    private static readonly EntryId OtherRowEntry = EntryId.New();
    private static readonly DateTimeOffset WithdrawnAt = new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly CapturePolicyPolicy Policy = new();

    // The generated principal shapes. AllowListed carries ListOwner, the
    // person every AllowList policy names; LiveCompetitor and Withdrawn are
    // CompetitorPerson, whose standing the competitor modes read.
    private const int OrganiserPrincipal = 0;
    private const int SystemPrincipal = 1;
    private const int Unlinked = 2;
    private const int MerelyRegistered = 3;
    private const int LiveCompetitor = 4;
    private const int WithdrawnCompetitor = 5;
    private const int AllowListed = 6;

    // The generated capture commands: opening an entry for the caller's own
    // competitor (0) or another's (1), capturing on an index row bound to the
    // caller's own competitor (2) or another's (3).
    private const int OpenOwnEntry = 0;
    private const int OpenOtherEntry = 1;
    private const int CaptureOwnRow = 2;
    private const int CaptureOtherRow = 3;

    [Fact]
    public void An_allowed_capturer_is_always_an_organiser_a_live_competitor_an_own_entry_competitor_or_a_listed_person()
    {
        var coverage = new Coverage();

        (from mode in Gen.Enum<CapturePolicyMode>()
         from principal in Gen.Int[OrganiserPrincipal, AllowListed]
         from command in Gen.Int[OpenOwnEntry, CaptureOtherRow]
         select (mode, principal, command))
        .Sample(t =>
        {
            var outcome = Authorize(t.mode, t.principal, t.command, unlinkedMustNotLookupCompetitors: false);
            coverage.Hit(t.mode, outcome.Allowed ? "allowed" : "denied");

            if (!outcome.Allowed)
            {
                return;
            }

            SpecAllows(t.principal, t.mode, OwnEntry(t.command)).Should().BeTrue(
                "an allowed capturer is an organiser, a live competitor (own entry only under OwnEntryOnly) or an allow-list member — never a merely registered person");
        }, iter: 600);

        coverage.RequireReachedAllowed([
            CapturePolicyMode.OrganisersOnly, CapturePolicyMode.CompetitorsOnly,
            CapturePolicyMode.OwnEntryOnly, CapturePolicyMode.AllowList,
        ]);
        coverage.RequireReachedDenied([
            CapturePolicyMode.OrganisersOnly, CapturePolicyMode.CompetitorsOnly,
            CapturePolicyMode.OwnEntryOnly, CapturePolicyMode.AllowList,
        ]);
    }

    [Fact]
    public void A_signed_in_identity_linked_to_no_person_is_denied_under_every_mode_the_model_can_hold()
    {
        var coverage = new Coverage();

        (from mode in Gen.Enum<CapturePolicyMode>()
         from nobody in Gen.Int[Unlinked, MerelyRegistered]
         from command in Gen.Int[OpenOwnEntry, CaptureOtherRow]
         select (mode, nobody, command))
        .Sample(t =>
        {
            var outcome = Authorize(
                t.mode, t.nobody, t.command, unlinkedMustNotLookupCompetitors: t.nobody == Unlinked);

            outcome.Allowed.Should().BeFalse(
                "{0}: an identity linked to no person, and a person the mode's own arms do not name, are nobodies — the policy denies them", t.mode);
            outcome.Code.Should().Be("auth.capturePolicy.denied");
            coverage.Hit(t.mode, t.nobody == Unlinked ? "unlinked" : "merelyRegistered");
        }, iter: 400);

        coverage.RequireReachedForNobody([
            CapturePolicyMode.OrganisersOnly, CapturePolicyMode.CompetitorsOnly,
            CapturePolicyMode.OwnEntryOnly, CapturePolicyMode.AllowList,
        ]);
    }

    // ------------------------------------------------------------ the spec

    /// <summary>
    /// The invariant's own classes, independent of the policy's code: an
    /// organiser or the system actor (which rides the Organiser role), an
    /// allow-list member under AllowList, a live competitor under
    /// CompetitorsOnly, and the same live competitor bound to their own entry
    /// under OwnEntryOnly. Any other allow is the property's failure.
    /// </summary>
    private static bool SpecAllows(int principal, CapturePolicyMode mode, bool ownEntry) =>
        principal is OrganiserPrincipal or SystemPrincipal
        || mode switch
        {
            CapturePolicyMode.AllowList => principal == AllowListed,
            CapturePolicyMode.CompetitorsOnly => principal is LiveCompetitor or AllowListed,
            CapturePolicyMode.OwnEntryOnly => (principal is LiveCompetitor or AllowListed) && ownEntry,
            _ => false,
        };

    private static bool OwnEntry(int command) => command is OpenOwnEntry or CaptureOwnRow;

    // --------------------------------------------------- driving the policy

    private static AuthzOutcome Authorize(CapturePolicyMode mode, int principal, int command, bool unlinkedMustNotLookupCompetitors)
    {
        var policy = mode == CapturePolicyMode.AllowList
            ? new CapturePolicy(mode, [ListOwner])
            : new CapturePolicy(mode, []);

        ICompetitionsQuery competitions = unlinkedMustNotLookupCompetitors && principal == Unlinked
            ? new ThrowOnCompetitorLookup(policy)
            : CompetitionsWith(policy, principal);

        var entries = new FakeEntryQuery();
        entries.Seed(new EntrySummary(
            OwnRowEntry, Competition, 0, 1, 1, GroupId.New(), OwnCompetitor, ReflightRole.Original));
        entries.Seed(new EntrySummary(
            OtherRowEntry, Competition, 0, 1, 1, GroupId.New(), OtherCompetitor, ReflightRole.Original));

        var user = PrincipalFor(principal);
        object capture = command switch
        {
            OpenOwnEntry => new OpenEntry(Competition, 0, 1, 1, GroupId.New(), OwnCompetitor),
            OpenOtherEntry => new OpenEntry(Competition, 0, 1, 1, GroupId.New(), OtherCompetitor),
            CaptureOwnRow => new CaptureMeasurement(OwnRowEntry, 1, "flightTime", MeasuredValue.Of(99m)),
            _ => new CaptureMeasurement(OtherRowEntry, 1, "flightTime", MeasuredValue.Of(99m)),
        };

        return Policy.AuthorizeAsync(
            capture, user,
            new FakeServiceProvider(new Dictionary<Type, object>
            {
                [typeof(ICompetitionsQuery)] = competitions,
                [typeof(IEntryQuery)] = entries,
            }),
            TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    private static ICurrentUser PrincipalFor(int principal) => principal switch
    {
        OrganiserPrincipal => new FakeCurrentUser(IsAuthenticated: true, PersonId: OrganiserPerson, HeldRoles: [PersonRole.Organiser]),
        SystemPrincipal => new SystemCurrentUser(),
        Unlinked => new FakeCurrentUser(IsAuthenticated: true, Provider: "mock", Subject: "unlinked"),
        MerelyRegistered => new FakeCurrentUser(IsAuthenticated: true, PersonId: CompetitorPerson),
        LiveCompetitor or WithdrawnCompetitor => new FakeCurrentUser(IsAuthenticated: true, PersonId: CompetitorPerson, HeldRoles: [PersonRole.Competitor]),
        _ => new FakeCurrentUser(IsAuthenticated: true, PersonId: ListOwner, HeldRoles: [PersonRole.Competitor]),
    };

    private static FakeCompetitionsQuery CompetitionsWith(CapturePolicy policy, int principal)
    {
        var competitions = new FakeCompetitionsQuery();
        competitions.SeedCapturePolicy(Competition, policy);
        if (principal is LiveCompetitor or AllowListed)
        {
            competitions.SeedCompetitor(Competition, PersonOf(principal), new CompetitorLookup(OwnCompetitor, WithdrawnAt: null));
        }
        else if (principal == WithdrawnCompetitor)
        {
            competitions.SeedCompetitor(Competition, CompetitorPerson, new CompetitorLookup(OwnCompetitor, WithdrawnAt));
        }

        return competitions;
    }

    private static PersonId PersonOf(int principal) => principal switch
    {
        OrganiserPrincipal => OrganiserPerson,
        MerelyRegistered or LiveCompetitor or WithdrawnCompetitor => CompetitorPerson,
        _ => ListOwner,
    };

    /// <summary>
    /// The ordering proof for D10 step 4: the unlinked deny precedes the
    /// competitor lookup, so any lookup attempt fails the sample outright
    /// instead of reading as "holds no competitor".
    /// </summary>
    private sealed class ThrowOnCompetitorLookup(CapturePolicy policy) : ICompetitionsQuery
    {
        public Task<IReadOnlyList<CompetitionSummary>> SearchAsync(
            DateOnly? onOrAfter, string? classContentHash, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CapturePolicy?> FindCapturePolicyAsync(CompetitionId competitionRef, CancellationToken cancellationToken = default) =>
            Task.FromResult<CapturePolicy?>(policy);

        public Task<CompetitorLookup?> FindCompetitorForPersonAsync(
            CompetitionId competitionRef, PersonId personId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The competitor lookup must not run for an unlinked identity.");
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

        public void Hit(CapturePolicyMode mode, string arm) => this.labels.TryAdd($"{mode}:{arm}", 0);

        public void RequireReached(params string[] expected) =>
            expected.Where(label => !this.labels.ContainsKey(label)).Should().BeEmpty(
                "branches [{0}] were never reached; hit: [{1}]",
                string.Join(", ", expected), string.Join(", ", this.labels.Keys));

        public void RequireReachedAllowed(IReadOnlyList<CapturePolicyMode> modes) =>
            RequireReached([.. modes.Select(mode => $"{mode}:allowed")]);

        public void RequireReachedDenied(IReadOnlyList<CapturePolicyMode> modes) =>
            RequireReached([.. modes.Select(mode => $"{mode}:denied")]);

        public void RequireReachedForNobody(IReadOnlyList<CapturePolicyMode> modes) =>
            RequireReached([
                .. modes.SelectMany(mode => new[] { $"{mode}:unlinked", $"{mode}:merelyRegistered" }),
            ]);
    }
}
