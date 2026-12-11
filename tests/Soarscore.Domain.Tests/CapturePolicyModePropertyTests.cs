// Property test — the capture-policy mode set: every capture policy a
// competition can hold names one of the four surviving modes (OrganisersOnly,
// CompetitorsOnly, OwnEntryOnly, AllowList). The generator ranges over every
// CapturePolicyMode member the type can express, so the enum's member set is
// the specification the assertion checks against: the property holds exactly
// when no member outside the surviving four can be configured and folded.

using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class CapturePolicyModePropertyTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly ClassDefinition SampleDefinition = Corpus.All[0].Definition;

    private static readonly CapturePolicyMode[] SurvivingModes =
    [
        CapturePolicyMode.OrganisersOnly,
        CapturePolicyMode.CompetitorsOnly,
        CapturePolicyMode.OwnEntryOnly,
        CapturePolicyMode.AllowList,
    ];

    private static Competition SampleCompetition() =>
        Competition.Create(new CompetitionCreated(
            CompetitionId.New(), "Club Champs 2026", "Auckland",
            new DateOnly(2026, 9, 15), new DateOnly(2026, 9, 16),
            "1.0.0",
            new AdoptedRules
            {
                Definition = SampleDefinition,
                SourceClassId = "content-hash-abc123",
                SourceVersion = SampleDefinition.Version,
                AdoptedAt = Now,
            },
            Now));

    [Fact]
    public void Every_capture_policy_a_competition_can_hold_names_one_of_the_four_surviving_modes()
    {
        var coverage = new Coverage();

        (from mode in Gen.Enum<CapturePolicyMode>()
         from capturerCount in Gen.Int[0, 2]
         select (mode, capturerCount))
        .Sample(t =>
        {
            var capturers = Enumerable.Range(0, t.capturerCount).Select(_ => PersonId.New()).ToArray();
            var result = Competition.ConfigureCapturePolicy(new CapturePolicy(t.mode, capturers), Now);

            if (result.IsSuccess)
            {
                var folded = SampleCompetition().Apply(result.Value);
                folded.CapturePolicy!.Mode.Should().BeOneOf(
                    SurvivingModes,
                    "a competition holds only configurations whose mode is one of the four surviving modes");
                coverage.Hit(string.Create(CultureInfo.InvariantCulture, $"accepted:{t.mode}"));
            }
            else
            {
                result.Code.Should().BeOneOf(
                    "competition.capturePolicy.emptyAllowList",
                    "competition.capturePolicy.capturersIgnored",
                    "the configure decide refuses only its two shape defects, never a mode");
                coverage.Hit(t.mode == CapturePolicyMode.AllowList ? "refused:emptyAllowList" : "refused:capturersIgnored");
            }
        }, iter: 200);

        coverage.RequireReached(
            "accepted:OrganisersOnly", "accepted:CompetitorsOnly", "accepted:OwnEntryOnly", "accepted:AllowList",
            "refused:emptyAllowList", "refused:capturersIgnored");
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
