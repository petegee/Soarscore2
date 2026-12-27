// CapturePolicyPolicy's truth table: the seven steps in order (first match wins), the two deliberate non-denials and the
// fail-closed branches, using real C-mapped commands (OpenEntry competition-scoped, CaptureMeasurement entry-scoped).

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Auth.Policies;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

// The two Shared folders each carry their own internal FakeServiceProvider (duplicate by design), so this file names one explicitly.
using FakeServiceProvider = Soarscore.Application.Tests.Common.Competitions.FakeServiceProvider;

namespace Soarscore.Application.Tests.Auth;

public class CapturePolicyPolicyTests
{
    private static readonly CompetitionId Competition = CompetitionId.New();
    private static readonly PersonId CompetitorPerson = PersonId.New();
    private static readonly PersonId OtherPerson = PersonId.New();
    private static readonly CompetitorId OwnCompetitor = CompetitorId.New();
    private static readonly CompetitorId OtherCompetitor = CompetitorId.New();
    private static readonly EntryId KnownEntry = EntryId.New();
    private static readonly EntryId UnknownEntry = EntryId.New();
    private static readonly DateTimeOffset WithdrawnAt = new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly CapturePolicyPolicy Policy = new();

    private static readonly ICurrentUser Anonymous = new FakeCurrentUser();
    private static readonly ICurrentUser Unlinked = new FakeCurrentUser(IsAuthenticated: true, Provider: "auth0", Subject: "sub-1");
    private static readonly ICurrentUser Competitor = new FakeCurrentUser(IsAuthenticated: true, PersonId: CompetitorPerson, HeldRoles: [PersonRole.Competitor]);
    private static readonly ICurrentUser Organiser = new FakeCurrentUser(IsAuthenticated: true, PersonId: OtherPerson, HeldRoles: [PersonRole.Organiser]);

    private static OpenEntry OpenEntryCommand() => new(
        Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
        GroupRef: GroupId.New(), CompetitorRef: CompetitorId.New());

    // The competitor modes bind on the body's CompetitorRef (OpenEntry) or the index row's (entry-scoped),
    // so these tests name the competitor explicitly instead of minting one per command.
    private static OpenEntry OpenEntryFor(CompetitorId competitorRef, ReflightRole role = ReflightRole.Original) => new(
        Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
        GroupRef: GroupId.New(), CompetitorRef: competitorRef, Role: role);

    private static CaptureMeasurement CaptureCommand(EntryId entryRef) => new(
        entryRef, FlightSequence: 1, Metric: "flightTime", MeasuredValue.Of(120.5m));

    private static FakeServiceProvider ServicesWith(ICompetitionsQuery? competitions = null, IEntryQuery? entries = null)
    {
        var services = new Dictionary<Type, object>();
        if (competitions is not null)
        {
            services[typeof(ICompetitionsQuery)] = competitions;
        }

        if (entries is not null)
        {
            services[typeof(IEntryQuery)] = entries;
        }

        return new FakeServiceProvider(services);
    }

    private static FakeEntryQuery IndexWith(EntryId entryRef) => SeedIndex(new EntrySummary(
        entryRef, Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
        GroupId.New(), CompetitorId.New(), ReflightRole.Original));

    private static FakeEntryQuery SeedIndex(params EntrySummary[] summaries)
    {
        var index = new FakeEntryQuery();
        foreach (var summary in summaries)
        {
            index.Seed(summary);
        }

        return index;
    }

    private static FakeCompetitionsQuery WithPolicy(CapturePolicy? policy)
    {
        var competitions = new FakeCompetitionsQuery();
        competitions.SeedCapturePolicy(Competition, policy);
        return competitions;
    }

    // A competitor-mode policy with the caller's standing seeded (null standing = holds no competitor here).
    private static FakeCompetitionsQuery CompetitorModes(CapturePolicyMode mode, CompetitorLookup? standing)
    {
        var competitions = WithPolicy(new CapturePolicy(mode, []));
        if (standing is not null)
        {
            competitions.SeedCompetitor(Competition, CompetitorPerson, standing);
        }

        return competitions;
    }

    private static FakeEntryQuery IndexRow(EntryId entryRef, CompetitorId competitorRef, ReflightRole role = ReflightRole.Original) =>
        SeedIndex(new EntrySummary(
            entryRef, Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
            GroupId.New(), competitorRef, role));

    /// <summary>
    /// The unlinked deny precedes the competitor lookup under the competitor modes, so any lookup attempt fails the test
    /// outright instead of reading as "holds no competitor".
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

        public Task<IReadOnlyList<CompetitionCompetitorRow>> FindCompetitorRowsForPersonAsync(
            PersonId personId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    // ---- D10 step 1: not authenticated (401) -------------------------------

    [Fact]
    public async Task Anonymous_is_denied_notAuthenticated()
    {
        var outcome = await Policy.AuthorizeAsync(OpenEntryCommand(), Anonymous, ServicesWith(), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.notAuthenticated");
        outcome.Message.Should().NotBeNullOrEmpty();
    }

    // ---- D10 step 2: organiser always passes, before any read ---------------

    [Fact]
    public async Task An_organiser_passes_whatever_the_competitions_policy_says()
    {
        // No policy seeded: the organiser never reads the competitions or entry index, so the bare service provider is legitimate.
        var outcome = await Policy.AuthorizeAsync(OpenEntryCommand(), Organiser, ServicesWith(), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
        outcome.Code.Should().BeNull();
    }

    // ---- D10 step 3: OrganisersOnly, and the no-configured-policy default --

    [Fact]
    public async Task A_competition_with_no_configured_policy_evaluates_as_OrganisersOnly()
    {
        var outcome = await Policy.AuthorizeAsync(OpenEntryCommand(), Competitor, ServicesWith(WithPolicy(null)), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task OrganisersOnly_denies_a_competitor()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryCommand(), Competitor, ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.OrganisersOnly, []))), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    // ---- D10 step 4: an unlinked identity is nobody -------------------------

    [Fact]
    public async Task An_authenticated_unlinked_identity_is_denied_even_when_the_policy_is_open()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryCommand(), Unlinked, ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.CompetitorsOnly, []))), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task An_authenticated_unlinked_identity_is_denied_on_an_allow_list_too()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryCommand(), Unlinked, ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [CompetitorPerson]))), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    // ---- D10 step 5: the allow-list ------------------------------------------

    [Fact]
    public async Task An_allow_list_containing_the_person_allows_them()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryCommand(), Competitor, ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [OtherPerson, CompetitorPerson]))), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task An_allow_list_not_containing_the_person_denies_them()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryCommand(), Competitor, ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [OtherPerson]))), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    // ---- Entry-scoped resolution: the competition comes off the index row ---

    [Fact]
    public async Task An_entry_scoped_capture_resolves_the_competition_through_the_entry_index_and_applies_its_policy()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [CompetitorPerson])), IndexWith(KnownEntry)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task An_entry_scoped_capture_resolves_the_competition_for_a_denial_too()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [OtherPerson])), IndexWith(KnownEntry)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    // ---- Entry not found ⇒ allow through (the handler owns *.notFound) -------

    [Fact]
    public async Task An_entry_scoped_capture_for_an_entry_the_index_does_not_know_is_allowed_through()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(UnknownEntry), Competitor, ServicesWith(WithPolicy(null), SeedIndex()), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task The_entry_not_found_pass_through_applies_to_an_unlinked_identity_too()
    {
        // The pass-through is about the resource not existing, not the
        // principal — nothing is being authorised for a nonexistent EntryRef.
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(UnknownEntry), Unlinked, ServicesWith(WithPolicy(null), SeedIndex()), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    // ---- Fail-closed: wiring bugs deny, never guess ---------------------------

    [Fact]
    public async Task A_capture_command_carrying_neither_scope_marker_fails_closed()
    {
        // Only reachable if a C-mapped command stops implementing its marker —
        // the policy must refuse, not guess a competition.
        var outcome = await Policy.AuthorizeAsync(
            new RenamePerson(CompetitorPerson, "New Name"), Competitor, ServicesWith(WithPolicy(null)), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.policyMissing");
    }

    [Fact]
    public async Task A_missing_entry_index_fails_closed()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(UnknownEntry), Competitor, ServicesWith(WithPolicy(null), entries: null), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.policyMissing");
    }

    [Fact]
    public async Task A_missing_competitions_index_fails_closed()
    {
        var outcome = await Policy.AuthorizeAsync(OpenEntryCommand(), Competitor, ServicesWith(competitions: null), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.policyMissing");
    }

    // ---- D10 step 6: CompetitorsOnly -----------------------------------------
    // Any live competitor may enter scores for anyone; missing or withdrawn denies with auth.capturePolicy.denied.

    [Fact]
    public async Task CompetitorsOnly_allows_a_live_competitor_to_open_any_entry()
    {
        // The body names ANOTHER competitor — CompetitorsOnly binds nothing.
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.CompetitorsOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task CompetitorsOnly_allows_a_live_competitor_an_entry_scoped_capture()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(
                CompetitorModes(CapturePolicyMode.CompetitorsOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null)),
                IndexRow(KnownEntry, OtherCompetitor)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task CompetitorsOnly_denies_a_person_holding_no_competitor()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.CompetitorsOnly, standing: null)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task CompetitorsOnly_denies_a_withdrawn_competitor()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OwnCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.CompetitorsOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task CompetitorsOnly_denies_an_unlinked_identity_without_touching_the_competitor_index()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Unlinked,
            ServicesWith(new ThrowOnCompetitorLookup(new CapturePolicy(CapturePolicyMode.CompetitorsOnly, []))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task An_organiser_passes_under_CompetitorsOnly_without_any_read()
    {
        // The bare provider carries neither read port — Allow proves the
        // organiser pass precedes every read.
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Organiser, ServicesWith(), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task An_organiser_passes_under_OwnEntryOnly_without_any_read()
    {
        // Entry-scoped, and still no index seeded: the organiser never reads
        // the entry row, the policy, or the competitor map.
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Organiser, ServicesWith(), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    // ---- D10 step 7: OwnEntryOnly --------------------------------------------
    // The competitor gate first, then the body's or index row's CompetitorRef must be the caller's own, else auth.capturePolicy.notOwnEntry.

    [Fact]
    public async Task OwnEntryOnly_allows_opening_the_callers_own_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OwnCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task OwnEntryOnly_allows_capturing_on_the_callers_own_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(
                CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null)),
                IndexRow(KnownEntry, OwnCompetitor)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task OwnEntryOnly_denies_opening_another_competitors_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.notOwnEntry");
    }

    [Fact]
    public async Task OwnEntryOnly_denies_capturing_on_another_competitors_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(
                CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null)),
                IndexRow(KnownEntry, OtherCompetitor)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.notOwnEntry");
    }

    [Fact]
    public async Task OwnEntryOnly_denies_a_caller_with_no_competitor_whatever_the_body_names()
    {
        // Decision 5: no probing/ghost opens — the denial names the gate, not
        // the mismatch.
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OtherCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.OwnEntryOnly, standing: null)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task OwnEntryOnly_denies_a_withdrawn_competitor_even_for_their_own_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OwnCompetitor), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task OwnEntryOnly_allows_a_reflight_role_open_of_the_callers_own_entry()
    {
        // Decision 3: any own entry, not Original-only — make-ups keep
        // working. The binding reads CompetitorRef only; the role is data.
        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OwnCompetitor, ReflightRole.Filler), Competitor,
            ServicesWith(CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null))),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    [Fact]
    public async Task OwnEntryOnly_allows_capturing_on_a_reflight_role_row_of_the_callers_own_entry()
    {
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(
                CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, WithdrawnAt: null)),
                IndexRow(KnownEntry, OwnCompetitor, ReflightRole.Entitled)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue();
    }

    // ---- Fail-closed: the new port through the entry-scoped shape -------------

    [Fact]
    public async Task An_entry_scoped_capture_under_a_competitor_mode_without_a_competitions_index_fails_closed()
    {
        // The entry index resolves, but the policy + standing port is missing
        // — the binding cannot be evaluated, so the pipeline fails closed.
        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), Competitor,
            ServicesWith(competitions: null, entries: IndexRow(KnownEntry, OwnCompetitor)),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.policyMissing");
    }

    // ---- Round-state blindness: the target's round never gates ---------------
    // Round state is never read: a mutant denying because `target.RoundOrdinal > 1` or another entry is in a later round fails here.
    [Fact]
    public async Task A_capture_on_an_entry_in_a_later_round_than_the_noise_is_allowed()
    {
        var allowed = new FakeCurrentUser(IsAuthenticated: true, PersonId: CompetitorPerson, Provider: "mock", Subject: "allow");
        var target = new EntrySummary(
            KnownEntry, Competition, PhaseOrdinal: 2, RoundOrdinal: 5, TaskRoundOrdinal: 5,
            GroupId.New(), CompetitorId.New(), ReflightRole.Original);
        var noise = new EntrySummary(
            EntryId.New(), Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
            GroupId.New(), CompetitorId.New(), ReflightRole.Original);

        var competitions = WithPolicy(new CapturePolicy(CapturePolicyMode.AllowList, [CompetitorPerson]));
        var entries = SeedIndex(target, noise);

        var outcome = await Policy.AuthorizeAsync(
            CaptureCommand(KnownEntry), allowed,
            ServicesWith(competitions, entries),
            TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeTrue(
            "the allow-list names this principal and round state is not a policy input (NFR-4)");
    }

    // ---- Fail-closed: shapes the policy cannot evaluate ------------------------

    private sealed record NotAnOpenEntry(CompetitionId CompetitionRef) : ICompetitionScopedCommand;

    [Fact]
    public async Task An_unrecognised_mode_is_denied_with_the_capture_policy_code()
    {
        var competitions = CompetitorModes((CapturePolicyMode)99, new CompetitorLookup(OwnCompetitor, null));

        var outcome = await Policy.AuthorizeAsync(
            OpenEntryFor(OwnCompetitor), Competitor, ServicesWith(competitions), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.capturePolicy.denied");
    }

    [Fact]
    public async Task OwnEntryOnly_fails_closed_for_a_competition_scoped_command_that_is_not_an_open_entry()
    {
        var competitions = CompetitorModes(CapturePolicyMode.OwnEntryOnly, new CompetitorLookup(OwnCompetitor, null));

        var outcome = await Policy.AuthorizeAsync(
            new NotAnOpenEntry(Competition), Competitor, ServicesWith(competitions), TestContext.Current.CancellationToken);

        outcome.Allowed.Should().BeFalse();
        outcome.Code.Should().Be("auth.policyMissing");
    }
}
