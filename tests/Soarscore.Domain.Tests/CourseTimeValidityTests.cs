// A captured courseTime = 0 is a mis-capture, not a rulebook clause: on the inverted speed tasks
// (F3B C, F3F S) it would be the fastest time, so it must be NoResult.

using AwesomeAssertions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Domain.Scoring;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class CourseTimeValidityTests
{
    private static readonly Dictionary<string, MeasuredValue> TrueFlags = new()
    {
        ["courseCompleted"] = MeasuredValue.Of(true),
        ["landedInDefinedArea"] = MeasuredValue.Of(true),
        ["launchedWithin30s"] = MeasuredValue.Of(true),
        ["modelIntact"] = MeasuredValue.Of(true),
        ["clearedPlaneWithin5s"] = MeasuredValue.Of(true),
        ["seenEnteringCourse"] = MeasuredValue.Of(true),
        ["flownWithinRules"] = MeasuredValue.Of(true),
    };

    [Fact]
    public void F3B_TaskC_captured_zero_course_time_yields_NoResult()
    {
        var task = Resolve(SeedF3B.Definition, "C");
        var zero = Interpret(task, courseTime: 0m);
        var result = FlightSelector.SelectAndScore(
            null, task, [zero]);

        result.State.Should().Be(TaskResultState.NoResult);
    }

    [Fact]
    public void F3F_TaskS_captured_zero_course_time_yields_NoResult()
    {
        var task = Resolve(SeedF3F.Definition, "S");
        var zero = Interpret(task, courseTime: 0m);
        var result = FlightSelector.SelectAndScore(
            null, task, [zero]);

        result.State.Should().Be(TaskResultState.NoResult);
    }

    [Fact]
    public void F3B_TaskC_a_genuine_course_time_scores_Valid()
    {
        // Control: the gate refuses a captured zero, not a completed course.
        var task = Resolve(SeedF3B.Definition, "C");
        var genuine = Interpret(task, courseTime: 45m);
        var result = FlightSelector.SelectAndScore(
            null, task, [genuine]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(45m);
    }

    // ------------------------------------------------------------- helpers

    private static ResolvedTask Resolve(
        ClassDefinition definition, string taskCode)
    {
        var task = definition.Phases[0].Tasks.Single(t => t.Code == taskCode);
        return ParameterResolver.ResolveTask(task, new Dictionary<string, MeasuredValue>(), []);
    }

    private static InterpretedFlight Interpret(ResolvedTask task, decimal courseTime)
    {
        var metrics = new Dictionary<string, MeasuredValue>(TrueFlags)
        {
            ["courseTime"] = MeasuredValue.Of(courseTime),
        };
        return FlightInterpreter.Interpret(task, flightSequence: 1, metrics);
    }
}
