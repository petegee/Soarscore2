using System.Collections.Immutable;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>A declared instrument set is checked in a fixed order, and the first defect found is returned
/// under the caller's code prefix, always located at <c>$.instruments</c>.</summary>
public class InstrumentSetCheckTests
{
    private const string Prefix = "declareInstruments";
    private const string Path = "$.instruments";

    private static readonly ClassDefinition F3J = Corpus.All.First(c => c.FileName == "50-f3j").Definition;

    private static readonly LookupTerm Landing = new()
    {
        MetricRef = "landingDistance",
        Rows = [new LookupRow(10m, 100m), new LookupRow(20m, 50m), new LookupRow(null, 0m)],
    };

    private static string LandingUnit(ClassDefinition definition) =>
        definition.Phases.SelectMany(p => p.Tasks).SelectMany(t => t.Metrics).First(m => m.Name == "landingDistance").Unit!;

    private static ReadingScale ScaleOver(ClassDefinition definition, params ScaleMark[] marks) => new()
    {
        Unit = LandingUnit(definition),
        Marks = [.. marks],
        OffScaleReading = 0m,
    };

    private static ImmutableArray<DeclaredInstrument> Declare(string instrument, string metric, ReadingScale scale) =>
        [new() { Instrument = instrument, Metric = metric, Scale = scale }];

    private static ReadingScale Composable
    {
        get
        {
            var tape = TapeCorpus.All.First(t => t.FileName == "tape-nz-f3j-side").Tape;
            return new ReadingScale
            {
                Unit = tape.Unit,
                Marks = [.. tape.Marks.Select(m => new ScaleMark(m.UpTo!.Value, m.Reading))],
                OffScaleReading = tape.OffTapeReading,
            };
        }
    }

    private static ClassDefinition OnlyNormalisedLookup()
    {
        var phase = F3J.Phases[0];
        var task = phase.Tasks[0] with { Score = [], ScoreNormalised = [Landing] };
        return F3J with { Phases = [phase with { Tasks = [task] }] };
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_instrument_name_is_refused_before_anything_else(string name)
    {
        var defect = InstrumentSetCheck.Validate(F3J, Declare(name, "", Composable), Prefix);

        defect.Should().NotBeNull();
        defect.Code.Should().Be("declareInstruments.instrumentBlank");
        defect.Path.Should().Be(Path);
    }

    [Fact]
    public void A_repeated_instrument_name_is_refused()
    {
        var twice = Declare("t1", "landingDistance", Composable).Add(Declare("t1", "landingDistance", Composable)[0]);

        var defect = InstrumentSetCheck.Validate(F3J, twice, Prefix);

        defect!.Code.Should().Be("declareInstruments.duplicateInstrument");
        defect.Path.Should().Be(Path);
        defect.Message.Should().Contain("'t1'");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void A_blank_metric_name_is_refused(string metric)
    {
        var defect = InstrumentSetCheck.Validate(F3J, Declare("t1", metric, Composable), Prefix);

        defect!.Code.Should().Be("declareInstruments.metricBlank");
        defect.Path.Should().Be(Path);
        defect.Message.Should().Contain("'t1'");
    }

    [Fact]
    public void A_metric_no_adopted_task_declares_is_refused()
    {
        var defect = InstrumentSetCheck.Validate(F3J, Declare("t1", "noSuchMetric", Composable), Prefix);

        defect!.Code.Should().Be("declareInstruments.metricNotDeclared");
        defect.Path.Should().Be(Path);
        defect.Message.Should().Contain("'noSuchMetric'");
    }

    [Fact]
    public void A_non_numeric_metric_is_refused()
    {
        var defect = InstrumentSetCheck.Validate(F3J, Declare("t1", "touchedByCompetitor", Composable), Prefix);

        defect!.Code.Should().Be("declareInstruments.metricNotNumeric");
        defect.Path.Should().Be(Path);
        defect.Message.Should().Contain("'touchedByCompetitor'");
    }

    [Fact]
    public void A_tape_that_cannot_score_the_class_keeps_its_composition_code_and_names_the_instrument()
    {
        var straddling = ScaleOver(F3J, new ScaleMark(15m, 2m), new ScaleMark(1000m, 1m));

        var defect = InstrumentSetCheck.Validate(OnlyNormalisedLookup(), Declare("t1", "landingDistance", straddling), Prefix);

        defect!.Code.Should().Be("tapeComposition.straddledBand");
        defect.Path.Should().Be(Path);
        defect.Message.Should().Contain("Instrument 't1' cannot score metric 'landingDistance'");
    }

    [Fact]
    public void A_composable_or_empty_set_has_no_defect()
    {
        InstrumentSetCheck.Validate(F3J, Declare("t1", "landingDistance", Composable), Prefix).Should().BeNull();
        InstrumentSetCheck.Validate(F3J, [], Prefix).Should().BeNull();
    }
}
