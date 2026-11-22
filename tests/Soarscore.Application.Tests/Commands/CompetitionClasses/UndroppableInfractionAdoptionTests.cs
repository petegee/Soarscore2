using System.Collections.Immutable;
using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;
using static Soarscore.Application.Tests.Common.CompetitionClasses.ClassDefinitionFixtures;

namespace Soarscore.Application.Tests.Commands.CompetitionClasses;

/// <summary>
/// Adoption check 28 (every infraction a drop policy lists is declared and zeroes
/// a flight) and the additive JSON shape of <see cref="DropPolicy.UndroppableInfractions"/>.
/// A test-only class stands in for a real one.
/// </summary>
public class UndroppableInfractionAdoptionTests
{
    private const string Restart = "propellerTurningAfterRun";

    private static PenaltyDefinition Penalty(string code, params PenaltyEffect[] effects) => new()
    {
        InfractionType = code,
        Effects = [.. effects.Select(e => new PenaltyEffectSpec(e, e == PenaltyEffect.DeductPoints ? 100m : null))],
    };

    private static ClassDefinition ClassWith(
        ImmutableArray<string>? listed, params PenaltyDefinition[] penalties)
    {
        var definition = Minimal();
        return definition with
        {
            Penalties = [.. penalties],
            Phases =
            [
                definition.Phases[0] with
                {
                    Drops = [new DropPolicy { Dimension = DropDimension.ByRound, DropCount = 1, UndroppableInfractions = listed }],
                },
            ],
        };
    }

    [Fact]
    public void Check28_a_listed_zero_flight_infraction_validates_clean()
    {
        ClassDefinitionValidation.Validate(
            ClassWith([Restart], Penalty(Restart, PenaltyEffect.ZeroFlight))).Should().BeEmpty();
    }

    [Fact]
    public void Check28_a_listed_infraction_whose_effects_include_zero_flight_among_others_validates_clean()
    {
        ClassDefinitionValidation.Validate(
            ClassWith([Restart], Penalty(Restart, PenaltyEffect.ZeroFlight, PenaltyEffect.DeductPoints))).Should().BeEmpty();
    }

    [Fact]
    public void Check28_no_list_validates_clean()
    {
        ClassDefinitionValidation.Validate(
            ClassWith(null, Penalty(Restart, PenaltyEffect.ZeroFlight))).Should().BeEmpty();
    }

    [Fact]
    public void Check28_an_empty_list_validates_clean()
    {
        ClassDefinitionValidation.Validate(
            ClassWith([], Penalty(Restart, PenaltyEffect.ZeroFlight))).Should().BeEmpty();
    }

    [Fact]
    public void Check28_a_listed_infraction_the_class_does_not_declare_is_refused()
    {
        var defects = ClassDefinitionValidation.Validate(
            ClassWith([Restart], Penalty("somethingElse", PenaltyEffect.ZeroFlight)));

        defects.Should().ContainSingle().Which.Code
            .Should().Be("class-definition.check-28.undroppable-infraction-undeclared");
    }

    [Theory]
    [InlineData(PenaltyEffect.DeductPoints)]
    [InlineData(PenaltyEffect.ZeroRound)]
    [InlineData(PenaltyEffect.ZeroTask)]
    [InlineData(PenaltyEffect.Disqualify)]
    public void Check28_a_listed_infraction_with_no_zero_flight_effect_is_refused(PenaltyEffect effect)
    {
        var defects = ClassDefinitionValidation.Validate(
            ClassWith([Restart], Penalty(Restart, effect)));

        defects.Should().ContainSingle().Which.Code
            .Should().Be("class-definition.check-28.undroppable-infraction-not-zero-flight");
    }

    [Fact]
    public void Check28_every_bad_entry_in_the_list_is_reported_and_the_good_one_is_not()
    {
        var defects = ClassDefinitionValidation.Validate(
            ClassWith([Restart, "missing", "deduct"],
                Penalty(Restart, PenaltyEffect.ZeroFlight),
                Penalty("deduct", PenaltyEffect.DeductPoints)));

        defects.Select(d => d.Code).Should().BeEquivalentTo(
            "class-definition.check-28.undroppable-infraction-undeclared",
            "class-definition.check-28.undroppable-infraction-not-zero-flight");
    }

    [Fact]
    public void A_null_list_is_omitted_from_the_canonical_json_so_content_hashes_do_not_move()
    {
        var withoutList = ClassWith(null, Penalty(Restart, PenaltyEffect.ZeroFlight));

        var json = JsonSerializer.Serialize(withoutList, SoarscoreJson.Canonical);

        json.Should().NotContain("undroppableInfractions");
        JsonSerializer.Serialize(
            JsonSerializer.Deserialize<ClassDefinition>(json, SoarscoreJson.Ingestion)!, SoarscoreJson.Canonical)
            .Should().Be(json);
        ClassDefinitionHashing.ComputeContentHash(withoutList).Should().Be(
            ClassDefinitionHashing.ComputeContentHash(
                JsonSerializer.Deserialize<ClassDefinition>(json, SoarscoreJson.Ingestion)!));
    }

    [Fact]
    public void A_populated_list_round_trips_through_seed_json_under_the_undroppableInfractions_key_and_changes_the_hash()
    {
        var withList = ClassWith([Restart], Penalty(Restart, PenaltyEffect.ZeroFlight));
        var withoutList = withList with
        {
            Phases = [withList.Phases[0] with { Drops = [withList.Phases[0].Drops[0] with { UndroppableInfractions = null }] }],
        };

        var json = JsonSerializer.Serialize(withList, SoarscoreJson.Canonical);
        var reread = JsonSerializer.Deserialize<ClassDefinition>(json, SoarscoreJson.Ingestion)!;

        json.Should().Contain("\"undroppableInfractions\"");
        reread.Phases[0].Drops[0].UndroppableInfractions.Should().Equal(Restart);
        ClassDefinitionHashing.ComputeContentHash(withList).Should().NotBe(
            ClassDefinitionHashing.ComputeContentHash(withoutList));
    }
}
