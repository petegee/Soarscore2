using AwesomeAssertions;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

public class ClassDefinitionTaskLookupTests
{
    [Fact]
    public void A_task_code_declared_in_two_phases_resolves_to_the_earlier_phase()
    {
        var firstPhase = SeedF3B.Definition.Phases[0];
        var earlier = firstPhase.Tasks[0];
        var later = earlier with { Name = "Same code, later phase" };
        var definition = SeedF3B.Definition with
        {
            Phases = [firstPhase, firstPhase with { Ordinal = firstPhase.Ordinal + 1, Tasks = [later] }],
        };

        definition.FindTask(earlier.Code).Should().BeSameAs(earlier);
        definition.GetTask(earlier.Code).Should().BeSameAs(earlier);
    }

    [Fact]
    public void An_undeclared_task_code_is_absent_to_find_and_refused_by_get()
    {
        SeedF3B.Definition.FindTask("no-such-task").Should().BeNull();

        var act = () => SeedF3B.Definition.GetTask("no-such-task");

        act.Should().Throw<InvalidOperationException>().WithMessage("*'no-such-task'*");
    }
}
