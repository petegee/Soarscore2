// rem_scoring-test-coverage-gaps.md WI-5. The speed tasks' courseTime > 0
// validity gate is pinned by example: a captured courseTime = 0 with
// courseCompleted = true must refuse as NoResult — the mis-capture guard, not
// a rulebook clause. The seeds already carry the rationale
// (SeedF3B.cs:146, SeedF3F.cs:64: "a captured 0 is a mis-capture, not a
// course flown in zero time — courseCompleted=true alone does not rule that
// out, and a raw 0 would otherwise be crowned the group's winner").
//
// F3B Task C and F3F Task S are both inverted tasks (LowerIsBetter), so a raw
// zero would be the FASTEST time in the group: the gate exists exactly to
// stop that. A control flight with a genuine course time scores Valid —
// proving the refusal is the zero's, not the task's.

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
        var result = Soarscore.Domain.Scoring.FlightSelector.SelectAndScore(
            null, task, [zero]);

        result.State.Should().Be(TaskResultState.NoResult);
    }

    [Fact]
    public void F3F_TaskS_captured_zero_course_time_yields_NoResult()
    {
        var task = Resolve(SeedF3F.Definition, "S");
        var zero = Interpret(task, courseTime: 0m);
        var result = Soarscore.Domain.Scoring.FlightSelector.SelectAndScore(
            null, task, [zero]);

        result.State.Should().Be(TaskResultState.NoResult);
    }

    [Fact]
    public void F3B_TaskC_a_genuine_course_time_scores_Valid()
    {
        // Control: the gate refuses a captured zero, not a completed course.
        var task = Resolve(SeedF3B.Definition, "C");
        var genuine = Interpret(task, courseTime: 45m);
        var result = Soarscore.Domain.Scoring.FlightSelector.SelectAndScore(
            null, task, [genuine]);

        result.State.Should().Be(TaskResultState.Valid);
        result.RawScore.Should().Be(45m);
    }

    // ------------------------------------------------------------- helpers

    private static Soarscore.Domain.Scoring.ResolvedTask Resolve(
        Soarscore.Domain.PublishedClassDefinition.ClassDefinition definition, string taskCode)
    {
        var task = definition.Phases[0].Tasks.Single(t => t.Code == taskCode);
        return ParameterResolver.ResolveTask(task, new Dictionary<string, MeasuredValue>(), []);
    }

    private static InterpretedFlight Interpret(Soarscore.Domain.Scoring.ResolvedTask task, decimal courseTime)
    {
        var metrics = new Dictionary<string, MeasuredValue>(TrueFlags)
        {
            ["courseTime"] = MeasuredValue.Of(courseTime),
        };
        return FlightInterpreter.Interpret(task, flightSequence: 1, metrics);
    }
}
