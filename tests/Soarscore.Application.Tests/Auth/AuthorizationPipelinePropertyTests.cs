// Enforcement totality: AuthorizeAsync never throws or returns a malformed outcome for any message type and principal state, and denies anonymous.
// Capture-policy temporal blindness (NFR-4): the capture decision is invariant under insertion, removal or reordering of captured data.

using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Application.Tests.Common.Entries;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using FakeServiceProvider = Soarscore.Application.Tests.Common.Competitions.FakeServiceProvider;

namespace Soarscore.Application.Tests.Auth;

public class AuthorizationPipelinePropertyTests
{
    private static readonly CompetitionId Competition = CompetitionId.New();
    private static readonly PersonId ListOwner = PersonId.New();

    // The generated principal states. Allow-listed seeds the competition's policy with the principal's own id,
    // so that state exercises the allow path.
    private const int Anonymous = 0;
    private const int Unlinked = 1;
    private const int Competitor = 2;
    private const int Organiser = 3;
    private const int AllowListed = 4;
    private const int SystemActor = 5;

    private static readonly string[] StateNames =
    [
        "anonymous", "authenticated-unlinked", "competitor", "organiser", "allow-listed", "system",
    ];

    [Fact]
    public void The_pipeline_is_total_and_denies_anonymous_across_the_whole_table()
    {
        var messages = CommandPolicyTable.Table.Keys
            .Select(type => (Type: type, Message: Dummy.For(type)))
            .ToList();

        Gen.Int[Anonymous, SystemActor].Sample(state =>
        {
            var user = PrincipalFor(state);
            var competitions = new FakeCompetitionsQuery();
            var entries = new FakeEntryQuery();
            SeedPortsFor(state, messages, competitions, entries);
            var pipeline = PipelineFor(user, competitions, entries);

            foreach (var (type, message) in messages)
            {
                AuthzOutcome outcome;
                try
                {
                    outcome = pipeline.AuthorizeAsync(message, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    throw new Xunit.Sdk.XunitException(
                        $"{type.Name} × {StateNames[state]}: AuthorizeAsync threw — totality broken. {ex}", ex);
                }

                if (outcome.Allowed)
                {
                    outcome.Code.Should().BeNull($"{type.Name} × {StateNames[state]}: Allow carries no code");
                    outcome.Message.Should().BeNull($"{type.Name} × {StateNames[state]}: Allow carries no message");
                }
                else
                {
                    outcome.Code.Should().NotBeNullOrEmpty($"{type.Name} × {StateNames[state]}: Deny carries a code");
                    outcome.Message.Should().NotBeNullOrEmpty($"{type.Name} × {StateNames[state]}: Deny carries a message");
                }

                // The exact verdict per (MessageType, principal state) cell, with the documented table as oracle,
                // so flipping a row between OrganiserPolicy and AuthenticatedPolicy fails here.
                outcome.Allowed.Should().Be(
                    ExpectedVerdictFor(state, type),
                    $"{type.Name} × {StateNames[state]}: the documented policy table is the oracle");
            }
        });
    }

    /// <summary>
    /// The documented policy table (the oracle the mapping test also reads) translated into the verdict each principal
    /// state must see. It reads the documented kind, never the runtime table, so a flipped row fails from both sides.
    /// </summary>
    private static bool ExpectedVerdictFor(int state, Type message)
    {
        return DocumentedPolicyTable.Expected[message] switch
        {
            // O rows pass only for organiser (or system actor); AuthenticatedPolicy would allow any signed-in caller,
            // the privilege escalation this property exists to catch.
            "O" => state == Organiser || state == SystemActor,
            // A rows pass for any authenticated principal.
            "A" => state != Anonymous,
            // S rows pass for organiser (or system actor); the dummy's person id is random, so the self-arm never matches.
            "S" => state == Organiser || state == SystemActor,
            // K rows (contact details) pass for organiser (or system actor); the seeded policy's mode drives the rest.
            "K" => state == Organiser || state == SystemActor,
            // C rows resolve through the seeded capture policy: organiser and system pass OrganisersOnly, the allow-listed
            // principal is on the AllowList, and the unlinked and competitor states are denied.
            "C" => state == Organiser || state == SystemActor || state == AllowListed,
            _ => false,
        };
    }

    [Fact]
    public void The_capture_decision_is_invariant_under_arbitrary_captured_data_states()
    {
        var knownEntry = EntryId.New();
        var capture = new CaptureMeasurement(knownEntry, FlightSequence: 1, Metric: "flightTime", MeasuredValue.Of(99m));

        // One principal that must be allowed and one that must be denied, so the invariance cannot pass vacuously.
        var allowed = new FakeCurrentUser(IsAuthenticated: true, PersonId: ListOwner, Provider: "mock", Subject: "allow");
        var denied = new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Competitor]);

        // Noise rows' coordinates are generated independently of the target's, so a mutant that denies a capture because
        // another entry sits in a later round cannot survive.
        var noiseRow =
            from phase in Gen.Int[0, 2]
            from round in Gen.Int[1, 5]
            from taskRound in Gen.Int[1, 5]
            select (Phase: phase, Round: round, TaskRound: taskRound);
        var capturedDataState =
            from noise in noiseRow.Array[0, 20]
            from targetPhase in Gen.Int[0, 2]
            from targetRound in Gen.Int[1, 5]
            from targetTaskRound in Gen.Int[1, 5]
            select (Noise: noise, TargetPhase: targetPhase, TargetRound: targetRound, TargetTaskRound: targetTaskRound);

        capturedDataState.Sample(state =>
        {
            var target = new EntrySummary(
                knownEntry, Competition, state.TargetPhase, state.TargetRound, state.TargetTaskRound,
                GroupId.New(), CompetitorId.New(), ReflightRole.Original);

            var noiseRows = state.Noise
                .Select(noise => new EntrySummary(
                    EntryId.New(), Competition, noise.Phase, noise.Round, noise.TaskRound,
                    GroupId.New(), CompetitorId.New(), ReflightRole.Original))
                .ToArray();

            // The three operations the invariant names: insertion (baseline plus noise), removal (noise stripped) and reordering.
            var baseline = new[] { target };
            var inserted = baseline.Concat(noiseRows).ToArray();
            var removed = baseline;
            var reordered = noiseRows.Reverse().Prepend(target).ToArray();

            var baselineOutcome = Decide(capture, allowed, baseline);
            var deniedBaselineOutcome = Decide(capture, denied, baseline);

            // The pair is pinned: the allowed principal is allowed and the denied one denied, on an empty other-streams index.
            baselineOutcome.Allowed.Should().BeTrue("the allow-list names this principal");
            deniedBaselineOutcome.Allowed.Should().BeFalse("the list does not name this principal");

            foreach (var variant in new[] { inserted, removed, reordered })
            {
                Decide(capture, allowed, variant).Should().Be(baselineOutcome,
                    "inserting, removing or reordering other streams' capture data must not move the decision");
                Decide(capture, denied, variant).Should().Be(deniedBaselineOutcome,
                    "inserting, removing or reordering other streams' capture data must not move the decision");
            }
        });
    }

    private static AuthzOutcome Decide(CaptureMeasurement capture, ICurrentUser user, IReadOnlyList<EntrySummary> rows)
    {
        var competitions = new FakeCompetitionsQuery();
        competitions.SeedCapturePolicy(Competition, new CapturePolicy(CapturePolicyMode.AllowList, [ListOwner]));
        var entries = new FakeEntryQuery();
        foreach (var row in rows)
        {
            entries.Seed(row);
        }

        return PipelineFor(user, competitions, entries)
            .AuthorizeAsync(capture, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    [Fact]
    public void The_competitor_mode_decisions_are_invariant_under_arbitrary_captured_data_states()
    {
        // The same property for the two competitor modes: the decision reads configuration plus the target row's CompetitorRef,
        // never captured data, and the target row's role must not move it (any own entry, not Original-only).
        var knownEntry = EntryId.New();
        var capture = new CaptureMeasurement(knownEntry, FlightSequence: 1, Metric: "flightTime", MeasuredValue.Of(99m));

        var owner = PersonId.New();
        var ownCompetitor = CompetitorId.New();
        var allowed = new FakeCurrentUser(IsAuthenticated: true, PersonId: owner, Provider: "mock", Subject: "owner");
        var denied = new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Competitor]);

        // The noise rows get independently generated coordinates too, so the later-round path is exercised.
        var noiseRow =
            from phase in Gen.Int[0, 2]
            from round in Gen.Int[1, 5]
            from taskRound in Gen.Int[1, 5]
            select (Phase: phase, Round: round, TaskRound: taskRound);
        var capturedDataState =
            from noise in noiseRow.Array[0, 20]
            from targetPhase in Gen.Int[0, 2]
            from targetRound in Gen.Int[1, 5]
            from targetTaskRound in Gen.Int[1, 5]
            from role in Gen.Int[0, 2]
            select (Noise: noise, TargetPhase: targetPhase, TargetRound: targetRound, TargetTaskRound: targetTaskRound,
                Role: (ReflightRole)role);

        foreach (var mode in new[] { CapturePolicyMode.CompetitorsOnly, CapturePolicyMode.OwnEntryOnly })
        {
            capturedDataState.Sample(state =>
            {
                var target = new EntrySummary(
                    knownEntry, Competition, state.TargetPhase, state.TargetRound, state.TargetTaskRound,
                    GroupId.New(), ownCompetitor, state.Role);

                var noiseRows = state.Noise
                    .Select(noise => new EntrySummary(
                        EntryId.New(), Competition, noise.Phase, noise.Round, noise.TaskRound,
                        GroupId.New(), CompetitorId.New(), ReflightRole.Original))
                    .ToArray();

                var baseline = new[] { target };
                var inserted = baseline.Concat(noiseRows).ToArray();
                var removed = baseline;
                var reordered = noiseRows.Reverse().Prepend(target).ToArray();

                var baselineOutcome = DecideForCompetitorMode(mode, capture, allowed, owner, ownCompetitor, baseline);
                var deniedBaselineOutcome = DecideForCompetitorMode(mode, capture, denied, owner, ownCompetitor, baseline);

                baselineOutcome.Allowed.Should().BeTrue(
                    $"{mode}: this principal holds a live competitor — and the target row is their own");
                deniedBaselineOutcome.Allowed.Should().BeFalse(
                    $"{mode}: this principal holds no competitor here");

                foreach (var variant in new[] { inserted, removed, reordered })
                {
                    DecideForCompetitorMode(mode, capture, allowed, owner, ownCompetitor, variant).Should().Be(baselineOutcome,
                        $"{mode}: inserting, removing or reordering other streams' capture data must not move the decision");
                    DecideForCompetitorMode(mode, capture, denied, owner, ownCompetitor, variant).Should().Be(deniedBaselineOutcome,
                        $"{mode}: inserting, removing or reordering other streams' capture data must not move the decision");
                }
            });
        }
    }

    private static AuthzOutcome DecideForCompetitorMode(
        CapturePolicyMode mode,
        CaptureMeasurement capture,
        ICurrentUser user,
        PersonId owner,
        CompetitorId ownCompetitor,
        IReadOnlyList<EntrySummary> rows)
    {
        var competitions = new FakeCompetitionsQuery();
        competitions.SeedCapturePolicy(Competition, new CapturePolicy(mode, []));
        competitions.SeedCompetitor(Competition, owner, new CompetitorLookup(ownCompetitor, WithdrawnAt: null));
        var entries = new FakeEntryQuery();
        foreach (var row in rows)
        {
            entries.Seed(row);
        }

        return PipelineFor(user, competitions, entries)
            .AuthorizeAsync(capture, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }

    private static ICurrentUser PrincipalFor(int state) => state switch
    {
        Anonymous => new FakeCurrentUser(),
        Unlinked => new FakeCurrentUser(IsAuthenticated: true, Provider: "auth0", Subject: "unlinked"),
        Competitor => new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Competitor]),
        Organiser => new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Organiser]),
        AllowListed => new FakeCurrentUser(IsAuthenticated: true, PersonId: ListOwner, HeldRoles: [PersonRole.Competitor]),
        _ => new SystemCurrentUser(),
    };

    /// <summary>
    /// The real pipeline with the two read-model ports fixed to fakes — the
    /// only services the policies resolve.
    /// </summary>
    private static AuthorizationPipeline PipelineFor(ICurrentUser user, ICompetitionsQuery competitions, IEntryQuery entries) =>
        new(user, new FakeServiceProvider(new Dictionary<Type, object>
        {
            [typeof(ICompetitionsQuery)] = competitions,
            [typeof(IEntryQuery)] = entries,
        }));

    /// <summary>
    /// Seeds the read-model fakes from each message's scope markers, so C-mapped messages reach a real policy
    /// and the allow-listed state is on every allow-list consulted.
    /// </summary>
    private static void SeedPortsFor(
        int state,
        IReadOnlyList<(Type Type, object Message)> messages,
        FakeCompetitionsQuery competitions,
        FakeEntryQuery entries)
    {
        // The policy each state should meet: Unlinked is denied at step 4, Competitor at step 5, AllowListed allowed at step 5;
        // organiser and system pass, and anonymous is denied, before any read.
        var policy = state switch
        {
            Unlinked => new CapturePolicy(CapturePolicyMode.CompetitorsOnly, []),
            AllowListed or Competitor => new CapturePolicy(CapturePolicyMode.AllowList, [ListOwner]),
            _ => new CapturePolicy(CapturePolicyMode.OrganisersOnly, []),
        };

        foreach (var (type, message) in messages)
        {
            _ = type;
            if (message is ICompetitionScopedCommand competitionScoped)
            {
                competitions.SeedCapturePolicy(competitionScoped.CompetitionRef, policy);
            }

            if (message is IEntryScopedCommand entryScoped)
            {
                entries.Seed(new EntrySummary(
                    entryScoped.EntryRef, Competition, PhaseOrdinal: 0, RoundOrdinal: 1, TaskRoundOrdinal: 1,
                    GroupId.New(), CompetitorId.New(), ReflightRole.Original));
                competitions.SeedCapturePolicy(Competition, policy);
            }
        }
    }
}

/// <summary>
/// Reflection constructor for the property's message instances: every public constructor is satisfiable from primitives,
/// the strongly-typed ids' static factories (New/Of/Create/From), enums and empty lists. Cycles are broken per build.
/// </summary>
internal static class Dummy
{
    private const int MaxDepth = 8;

    private static readonly DateTimeOffset Now = new(2026, 9, 16, 9, 0, 0, TimeSpan.Zero);

    public static object For(Type type) => Build(type, [], 0);

    // `depth` is a recursion guard: it is checked against MaxDepth here and
    // threaded through the recursive calls, which is its whole purpose.
    // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
    private static object Build(Type type, Dictionary<Type, object> building, int depth)
    {
        if (depth > MaxDepth)
        {
            throw new Xunit.Sdk.XunitException($"Dummy build for {type.Name} exceeded depth {MaxDepth}.");
        }

        if (building.TryGetValue(type, out var cached))
        {
            return cached;
        }

        var underlying = Nullable.GetUnderlyingType(type);
        if (underlying is not null)
        {
            return Build(underlying, building, depth);
        }

        if (type == typeof(string))
        {
            return "wi-10";
        }

        if (type == typeof(bool))
        {
            return false;
        }

        if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte))
        {
            return Convert.ChangeType(1, type, CultureInfo.InvariantCulture);
        }

        if (type == typeof(decimal))
        {
            return 1m;
        }

        if (type == typeof(DateTimeOffset))
        {
            return Now;
        }

        if (type == typeof(Guid))
        {
            return Guid.NewGuid();
        }

        if (type.IsEnum)
        {
            return Enum.GetValues(type).GetValue(0)!;
        }

        foreach (var factory in type
                     .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                     .Where(m => m is { Name: "New" or "Of" or "Create" or "From" } && !m.ContainsGenericParameters)
                     .OrderBy(m => m.GetParameters().Length))
        {
            if (factory.GetParameters().Length == 0 && factory.ReturnType == type)
            {
                return factory.Invoke(null, [])!;
            }

            var parameters = factory.GetParameters();
            if (parameters.Length == 1
                && factory.ReturnType == type
                && (parameters[0].ParameterType == typeof(decimal)
                    || parameters[0].ParameterType == typeof(int)
                    || parameters[0].ParameterType == typeof(string)))
            {
                return factory.Invoke(null, [Build(parameters[0].ParameterType, building, depth + 1)])!;
            }
        }

        // Immutable collections expose Empty as a static field (ImmutableArray<T>) or property, with no public constructor.
        if (type.IsGenericType && type.Name is "ImmutableArray`1" or "ImmutableHashSet`1" or "ImmutableDictionary`2")
        {
            const System.Reflection.BindingFlags staticPublic = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            return (type.GetField("Empty", staticPublic)?.GetValue(null) ?? type.GetProperty("Empty", staticPublic)?.GetValue(null))
                ?? throw new Xunit.Sdk.XunitException($"Cannot build a dummy {type.Name}: no Empty member.");
        }

        if (type.IsInterface)
        {
            if (type.IsGenericType
                && type.GetGenericTypeDefinition() is var generic
                && (generic == typeof(IReadOnlyList<>)
                    || generic == typeof(IReadOnlyCollection<>)
                    || generic == typeof(IEnumerable<>)))
            {
                return Array.CreateInstance(type.GetGenericArguments()[0], 0);
            }

            throw new Xunit.Sdk.XunitException($"Cannot build a dummy {type.Name}: no static factory and no concrete type.");
        }

        // Abstract records are closed sets of sealed derived records: build a public one, deterministically by name.
        if (type.IsAbstract)
        {
            var derived = type.Assembly.GetTypes()
                .Where(t => t.IsVisible && t.IsSealed && !t.IsAbstract && type.IsAssignableFrom(t))
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .FirstOrDefault()
                ?? throw new Xunit.Sdk.XunitException($"Cannot build a dummy {type.Name}: no public sealed derived type.");

            return Build(derived, building, depth + 1);
        }

        var constructor = type.GetConstructors()
            .OrderBy(c => c.GetParameters().Length)
            .FirstOrDefault();

        // A parameterless message's value-type default constructor is invisible to GetConstructors, so build the default.
        // Content is irrelevant: the property denies anonymous callers before any handler touches it.
        if (constructor is null)
        {
            if (type.IsValueType)
            {
                return Activator.CreateInstance(type)!;
            }

            throw new Xunit.Sdk.XunitException($"Cannot build a dummy {type.Name}: no public constructor.");
        }

        var arguments = constructor.GetParameters()
            .Select(p => Build(p.ParameterType, building, depth + 1))
            .ToArray();

        var instance = constructor.Invoke(arguments);
        building[type] = instance;
        return instance;
    }
}
