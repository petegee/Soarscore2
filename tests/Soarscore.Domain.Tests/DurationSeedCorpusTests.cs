// The shipped seed classes declare their elapsed-time metric as the task's
// duration, and doing so changes no warning and no score: every seed task
// warns and scores exactly as it would with only the metrics named flightTime
// flagged. glideTime and courseTime sit in single-flight selections, so
// flagging them must stay silent.
//
// The comparison is exhaustive over the corpus, not sampled: every task of
// every seed, flown with 1 to 4 flights at times chosen to land clean,
// inside the turn-around margin and over the window.

using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class DurationSeedCorpusTests
{
    private static readonly string[] ElapsedTimeNames = ["flightTime", "glideTime", "courseTime"];

    private static IEnumerable<(string File, TaskDefinition Task, ImmutableArray<Parameter> Parameters)> AllSeedTasks() =>
        Corpus.All.SelectMany(c => c.Definition.Phases.SelectMany(p => p.Tasks)
            .Select(t => (c.FileName, t, c.Definition.Parameters)));

    [Fact]
    public void Every_seed_flags_each_flightTime_glideTime_and_courseTime_metric_as_its_duration_and_no_other()
    {
        foreach (var (file, task, _) in AllSeedTasks())
        {
            foreach (var metric in task.Metrics)
            {
                var expected = ElapsedTimeNames.Contains(metric.Name, StringComparer.Ordinal);
                (metric.Duration == true).Should().Be(
                    expected,
                    $"{file} task {task.Code} metric {metric.Name}");
            }
        }
    }

    [Fact]
    public void Seeds_warn_and_score_the_same_with_every_duration_flag_as_with_only_flightTime_flagged()
    {
        var warned = 0;
        var compared = 0;

        foreach (var (file, task, parameters) in AllSeedTasks())
        {
            var asDeclared = Resolve(task, parameters);
            var onlyFlightTime = Resolve(
                task with
                {
                    Metrics = [.. task.Metrics.Select(m => m with
                    {
                        Duration = m.Name == "flightTime" ? true : null,
                    })],
                },
                parameters);

            var window = task.Timing.WorkingTime is NumberOrParam.Literal literal ? literal.Value : 600m;
            foreach (var flights in new[] { 1, 2, 3, 4 })
            {
                foreach (var total in new[] { 100m * flights, 200m * flights, window - 0.5m, window, window + 1m })
                {
                    var times = Enumerable.Repeat(total / flights, flights).ToArray();
                    var declaredResult = FlightSelector.SelectAndScore(null, asDeclared, Interpret(asDeclared, times));
                    var baselineResult = FlightSelector.SelectAndScore(null, onlyFlightTime, Interpret(onlyFlightTime, times));

                    var declaredWarning = WindowPlausibility.Check(asDeclared, declaredResult, "p", "g", task.Code);
                    var baselineWarning = WindowPlausibility.Check(onlyFlightTime, baselineResult, "p", "g", task.Code);

                    var where = $"{file} task {task.Code}, {flights} flights totalling {total}";
                    declaredWarning?.Code.Should().Be(baselineWarning?.Code, where);
                    declaredResult.State.Should().Be(baselineResult.State, where);
                    declaredResult.RawScore.Should().Be(baselineResult.RawScore, where);

                    compared++;
                    if (baselineWarning is not null)
                        warned++;
                }
            }
        }

        compared.Should().BePositive();
        warned.Should().BePositive("the comparison must include cards that actually warn, or it proves nothing");
    }

    private static ResolvedTask Resolve(TaskDefinition task, ImmutableArray<Parameter> parameters)
    {
        var bindings = parameters.ToDictionary(p => p.Name, Bind);
        return ParameterResolver.ResolveTask(task, bindings, parameters);
    }

    private static MeasuredValue Bind(Parameter parameter)
    {
        if (parameter.DefaultValue is { } defaultValue)
            return defaultValue;
        if (parameter.AllowedValues.Length > 0)
            return parameter.AllowedValues[0];
        return parameter.Kind == MeasuredKind.Flag ? MeasuredValue.Of(true) : MeasuredValue.Of(360m);
    }

    private static ImmutableArray<InterpretedFlight> Interpret(ResolvedTask task, decimal[] times)
    {
        var flights = ImmutableArray.CreateBuilder<InterpretedFlight>(times.Length);
        foreach (var i in Enumerable.Range(0, times.Length))
        {
            var metrics = new Dictionary<string, MeasuredValue>();
            foreach (var metric in task.Metrics)
            {
                var isTime = ElapsedTimeNames.Contains(metric.Name, StringComparer.Ordinal)
                    || metric.Name == "targetTime";
                metrics[metric.Name] = metric.Kind switch
                {
                    MeasuredKind.Number => MeasuredValue.Of(isTime ? times[i] : 0m),
                    _ => metric.WhenNotRecorded ?? MeasuredValue.Of(true),
                };
            }
            flights.Add(FlightInterpreter.Interpret(task, i + 1, metrics));
        }
        return flights.ToImmutable();
    }
}
