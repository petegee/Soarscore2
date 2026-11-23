using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

/// <summary>
/// The GliderScore-parity F5J seed is the FAI F5J seed plus one thing: every drop
/// lists the motor-restart infraction as undroppable. The FAI seed lists none.
/// </summary>
public class F5JGliderscoreVariantSeedTests
{
    private const string Restart = "propellerTurningAfterRun";

    [Fact]
    public void The_FAI_seed_lists_no_undroppable_infraction_on_any_drop()
    {
        SeedF5J.Definition.Phases.SelectMany(p => p.Drops)
            .Should().OnlyContain(d => d.UndroppableInfractions == null);
    }

    [Fact]
    public void The_variant_lists_the_restart_on_every_drop_and_is_otherwise_the_FAI_class()
    {
        var variant = SeedF5JGliderscore.Definition;

        variant.Phases.SelectMany(p => p.Drops).Should().NotBeEmpty()
            .And.OnlyContain(d => d.UndroppableInfractions.HasValue
                && d.UndroppableInfractions.Value.SequenceEqual(new[] { Restart }));

        var withoutList = variant with
        {
            Version = SeedF5J.Definition.Version,
            Phases =
            [
                .. variant.Phases.Select(phase => phase with
                {
                    Drops = [.. phase.Drops.Select(drop => drop with { UndroppableInfractions = null })],
                }),
            ],
        };

        ClassDefinitionHashing.ComputeContentHash(withoutList)
            .Should().Be(ClassDefinitionHashing.ComputeContentHash(SeedF5J.Definition));
    }

    [Fact]
    public void The_variant_passes_adoption_validation()
    {
        ClassDefinitionValidation.Validate(SeedF5JGliderscore.Definition).Should().BeEmpty();
    }
}
