// Checks 29 and 30 over generated tasks: any mix of metric kinds, units and
// duration flags is refused exactly where the flag is not the task's single
// seconds-number duration, and accepted otherwise. Expected defects are
// recomputed here from the generated metrics, not from the validator.

using System.Collections.Immutable;
using AwesomeAssertions;
using CsCheck;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Xunit;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

public class DurationAdoptionPropertyTests
{
    // Reaches: no flag, one valid flag, two or more flags (check 29), flags on
    // Flag metrics and on non-seconds or unit-less numbers (check 30), and an
    // explicit false beside valid flags.
    private static readonly Gen<MetricDefinition> Metric =
        from kind in Gen.OneOfConst(MeasuredKind.Number, MeasuredKind.Number, MeasuredKind.Flag)
        from unit in Gen.OneOfConst<string?>("s", "s", "m", null)
        from flag in Gen.OneOfConst<bool?>(null, true, true, false)
        select new MetricDefinition
        {
            Name = "m",
            Kind = kind,
            Unit = kind == MeasuredKind.Flag ? null : unit,
            Duration = flag,
        };

    private static readonly Gen<ImmutableArray<MetricDefinition>> Metrics =
        Metric.List[0, 4].Select(list =>
            list.Select((m, i) => m with { Name = $"m{i}" }).ToImmutableArray());

    [Fact]
    public void A_task_is_refused_exactly_when_it_has_two_durations_or_a_duration_that_is_not_seconds_number()
    {
        Metrics.Sample(metrics =>
        {
            var baseline = Minimal();
            var task = baseline.Phases[0].Tasks[0] with { Metrics = metrics, Score = [] };
            var defects = ClassDefinitionValidation.Validate(WithSingleTask(baseline, task));

            var flagged = metrics.Select((m, i) => (m, i)).Where(x => x.m.Duration == true).ToList();
            var expected = new List<(string Code, string Path)>();
            if (flagged.Count > 1)
                expected.Add(("class-definition.check-29.duration-not-unique", "$.phases[0].tasks[0]"));
            expected.AddRange(flagged
                .Where(x => x.m.Kind != MeasuredKind.Number || x.m.Unit != "s")
                .Select(x => ("class-definition.check-30.duration-not-seconds-number",
                    $"$.phases[0].tasks[0].metrics[{x.i}].duration")));

            defects.Where(d => d.Code.StartsWith("class-definition.check-29", StringComparison.Ordinal)
                    || d.Code.StartsWith("class-definition.check-30", StringComparison.Ordinal))
                .Select(d => (d.Code, d.Path))
                .Should().BeEquivalentTo(expected);
        });
    }
}
