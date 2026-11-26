// Every GliderScore replay fixture declares its elapsed-time metrics as
// durations, and doing so changes no result and no warning: replayed with the
// flags as declared, every task-round row reads exactly as when only the
// metrics named flightTime are flagged. glideTime and courseTime sit in
// single-flight selections, so flagging them must add nothing.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Acceptance.Tests.Support;
using Soarscore.Acceptance.Tests.Support.Gliderscore;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;

namespace Soarscore.Acceptance.Tests;

[Trait("Category", "gliderscore")]
public sealed class DurationFlagReplayTests
{
    private static readonly string[] ElapsedTimeNames = ["flightTime", "glideTime", "courseTime"];

    public static IEnumerable<TheoryDataRow<string>> Slugs() =>
        CorpusReplayRegistry.ManifestEntries()
            .Where(entry => entry.Status == "active" && entry.Modes.Any(m => m.Mode == "parity"))
            .Select(entry => new TheoryDataRow<string>(entry.Slug) { TestDisplayName = entry.Slug });

    [Theory]
    [MemberData(nameof(Slugs))]
    public void The_fixture_class_flags_each_flightTime_glideTime_and_courseTime_metric_as_its_duration_and_no_other(
        string slug)
    {
        var definition = FixtureLoader.Load(slug).Definition;

        foreach (var metric in definition.Phases.SelectMany(p => p.Tasks).SelectMany(t => t.Metrics))
        {
            (metric.Duration == true).Should().Be(
                ElapsedTimeNames.Contains(metric.Name, StringComparer.Ordinal),
                $"{slug} metric {metric.Name}");
        }
    }

    [Theory]
    [MemberData(nameof(Slugs))]
    public async Task The_replay_reads_the_same_with_every_flag_as_with_only_flightTime_flagged(string slug)
    {
        var fixture = FixtureLoader.Load(slug);
        var onlyFlightTime = fixture with { Definition = FlagOnlyFlightTime(fixture.Definition) };

        var (declaredOutcome, _) = await GliderscoreRuns.ReplayAndCompareAsync(fixture);
        var (baselineOutcome, _) = await GliderscoreRuns.ReplayAndCompareAsync(onlyFlightTime);

        var declared = await ReadRowsAsync(declaredOutcome);
        var baseline = await ReadRowsAsync(baselineOutcome);

        declared.Should().NotBeEmpty();
        declared.Should().BeEquivalentTo(baseline, $"{slug}: flags as declared must read as only flightTime flagged");
    }

    private static ClassDefinition FlagOnlyFlightTime(ClassDefinition definition) =>
        definition with
        {
            Phases =
            [
                .. definition.Phases.Select(phase => phase with
                {
                    Tasks =
                    [
                        .. phase.Tasks.Select(task => task with
                        {
                            Metrics = [.. task.Metrics.Select(m => m with
                            {
                                Duration = m.Name == "flightTime" ? true : null,
                            })],
                        }),
                    ],
                }),
            ],
        };

    // Rows keyed by round, task-round and pilot number (stable across
    // replays; competitor ids are not), valued by state, scores and warning codes.
    private static async Task<Dictionary<string, string>> ReadRowsAsync(ReplayOutcome outcome)
    {
        var pilotByCompetitor = outcome.CompetitorByPilotNo.ToDictionary(p => p.Value, p => p.Key);
        var rows = new Dictionary<string, List<string>>();

        foreach (var taskRound in outcome.TaskRounds)
        {
            var groups = await ApiClient.GetAsync<List<GroupScoreView>>(
                AcceptanceFixture.Client,
                new Uri(
                    $"/task-round-result?competitionRef={outcome.CompetitionId.Value}&phaseOrdinal={outcome.PhaseOrdinal}"
                    + $"&roundOrdinal={taskRound.RoundOrdinal}&taskRoundOrdinal={taskRound.TaskRoundOrdinal}",
                    UriKind.RelativeOrAbsolute));

            foreach (var row in groups.SelectMany(g => g.Results))
            {
                var pilot = pilotByCompetitor.TryGetValue(row.CompetitorRef, out var pilotNo)
                    ? pilotNo.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : $"dummy {row.Label}";
                var key = $"{taskRound.RoundOrdinal}/{taskRound.TaskRoundOrdinal}/{pilot}";
                var value = $"{row.Role} {row.State} raw={row.RawScore} pre={row.PreNormalisationScore} "
                    + $"warnings=[{string.Join(',', row.Warnings.Select(w => w.Code).Order(StringComparer.Ordinal))}]";
                if (!rows.TryGetValue(key, out var values))
                    rows[key] = values = [];
                values.Add(value);
            }
        }

        return rows.ToDictionary(r => r.Key, r => string.Join(" | ", r.Value.Order(StringComparer.Ordinal)));
    }
}
