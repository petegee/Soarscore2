using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.People;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.SeedData;
using Xunit;

namespace Soarscore.Application.Tests;

public class CompetitionEventJsonTests
{
    private static readonly ClassDefinition SampleDefinition = Corpus.All[0].Definition;

    private static AdoptedRules SampleAdoptedRules() =>
        new()
        {
            Definition = SampleDefinition,
            SourceClassId = "content-hash-abc123",
            SourceVersion = SampleDefinition.Version,
            AdoptedAt = DateTimeOffset.UtcNow,
        };

    private static CompetitionCreated SampleCreatedEvent(DateTimeOffset? at = null) =>
        new(
            CompetitionId.New(),
            "Club Champs 2026",
            "Auckland",
            new DateOnly(2026, 3, 14),
            new DateOnly(2026, 3, 15),
            "1.0.0",
            SampleAdoptedRules(),
            at ?? DateTimeOffset.UtcNow);

    [Fact]
    public void Events_round_trip_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent created = SampleCreatedEvent();

        var json = JsonSerializer.Serialize(created, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<CompetitionCreated>();
    }

    [Fact]
    public void Created_event_serialises_with_the_kind_discriminator()
    {
        CompetitionEvent created = SampleCreatedEvent();

        var json = JsonSerializer.Serialize(created, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"competitionCreated\"");
    }

    [Fact]
    public void Created_event_round_trips_its_organiser_through_SoarscoreEventJson_byte_for_byte()
    {
        var organiser = PersonId.New();
        CompetitionEvent created = SampleCreatedEvent() with { OrganiserRef = organiser };

        var json = JsonSerializer.Serialize(created, SoarscoreEventJson.Options);

        json.Should().Contain($"\"organiserRef\":{{\"value\":\"{organiser.Value}\"}}");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<CompetitionCreated>().Which.OrganiserRef.Should().Be(organiser);
    }

    [Fact]
    public void Legacy_Created_payload_without_organiser_deserialises_to_null()
    {
        // WhenWritingNull omits the property, so an organiser-less event keeps the stored byte shape.
        CompetitionEvent created = SampleCreatedEvent();

        var json = JsonSerializer.Serialize(created, SoarscoreEventJson.Options);

        json.Should().NotContain("organiserRef");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);

        reread.Should().BeOfType<CompetitionCreated>().Which.OrganiserRef.Should().BeNull();
    }

    private static Competitor SampleCompetitor() =>
        new()
        {
            Id = CompetitorId.New(),
            PersonRef = PersonId.New(),
            CompetitorNumber = 1,
            RegisteredAt = DateTimeOffset.UtcNow,
        };

    [Fact]
    public void CompetitorRegistered_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent registered = new CompetitorRegistered(SampleCompetitor(), DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(registered, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<CompetitorRegistered>();
    }

    [Fact]
    public void CompetitorRegistered_serialises_its_PersonId_as_a_nested_value_object_not_flattened()
    {
        var competitor = SampleCompetitor();
        CompetitionEvent registered = new CompetitorRegistered(competitor, DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(registered, SoarscoreEventJson.Options);

        json.Should().Contain($"\"personRef\":{{\"value\":\"{competitor.PersonRef.Value}\"}}");
    }

    [Fact]
    public void CompetitorWithdrawn_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent withdrawn = new CompetitorWithdrawn(CompetitorId.New(), DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(withdrawn, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<CompetitorWithdrawn>();
    }

    // Two rounds with distinct TaskRef codes, so per-round TaskRef is actually serialised.
    private static PhaseDrawn SamplePhaseDrawnEvent(DateTimeOffset? at = null, string? prescribedBy = null)
    {
        static Round MakeRound(int ordinal, string taskRef)
        {
            var group1 = new Group
            {
                Id = GroupId.New(),
                Ordinal = 1,
                CompetitorRefs = [CompetitorId.New(), CompetitorId.New()],
            };
            var group2 = new Group
            {
                Id = GroupId.New(),
                Ordinal = 2,
                CompetitorRefs = [CompetitorId.New(), CompetitorId.New()],
            };
            var taskRound = new TaskRound
            {
                Ordinal = 1,
                State = TaskRoundState.Drawn,
                TaskRef = taskRef,
                Groups = [group1, group2],
            };

            return new Round { Ordinal = ordinal, TaskRounds = [taskRound] };
        }

        return new PhaseDrawn(
            PhaseOrdinal: 0,
            Type: PhaseType.Preliminary,
            Draw: new Draw { CreatedAt = at ?? DateTimeOffset.UtcNow, Status = "drawn" },
            Rounds: [MakeRound(1, "A"), MakeRound(2, "B")],
            At: at ?? DateTimeOffset.UtcNow,
            PrescribedBy: prescribedBy);
    }

    [Fact]
    public void PhaseDrawn_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<PhaseDrawn>();
    }

    [Fact]
    public void PhaseDrawn_round_trips_a_different_TaskRef_per_round()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);
        var reread = (PhaseDrawn)JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options)!;

        reread.Rounds.Select(r => r.TaskRounds[0].TaskRef).Should().Equal("A", "B");
    }

    // A multi-task PhaseDrawn (F3B shape): each round has task-rounds A, B, C with their own groups.
    private static PhaseDrawn SampleMultiTaskPhaseDrawnEvent(DateTimeOffset? at = null)
    {
        TaskRound MakeTaskRound(int ordinal, string taskRef) =>
            new()
            {
                Ordinal = ordinal,
                State = TaskRoundState.Drawn,
                TaskRef = taskRef,
                Groups =
                [
                    new Group
                    {
                        Id = GroupId.New(),
                        Ordinal = 1,
                        CompetitorRefs = [CompetitorId.New(), CompetitorId.New(), CompetitorId.New()],
                    },
                    new Group
                    {
                        Id = GroupId.New(),
                        Ordinal = 2,
                        CompetitorRefs = [CompetitorId.New(), CompetitorId.New(), CompetitorId.New()],
                    },
                ],
            };

        Round MakeRound(int ordinal) =>
            new()
            {
                Ordinal = ordinal,
                TaskRounds = [MakeTaskRound(1, "A"), MakeTaskRound(2, "B"), MakeTaskRound(3, "C")],
            };

        return new PhaseDrawn(
            PhaseOrdinal: 0,
            Type: PhaseType.Preliminary,
            Draw: new Draw { CreatedAt = at ?? DateTimeOffset.UtcNow, Status = "drawn" },
            Rounds: [MakeRound(1), MakeRound(2)],
            At: at ?? DateTimeOffset.UtcNow);
    }

    [Fact]
    public void PhaseDrawn_multi_task_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent drawn = SampleMultiTaskPhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<PhaseDrawn>();
    }

    [Fact]
    public void PhaseDrawn_multi_task_round_trips_three_TaskRefs_per_round_in_definition_order()
    {
        CompetitionEvent drawn = SampleMultiTaskPhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);
        var reread = (PhaseDrawn)JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options)!;

        reread.Rounds.Should().HaveCount(2);
        foreach (var round in reread.Rounds)
        {
            round.TaskRounds.Select(tr => tr.TaskRef).Should().Equal("A", "B", "C");
            round.TaskRounds.Select(tr => tr.Ordinal).Should().Equal(1, 2, 3);
            round.TaskRounds.Select(tr => tr.Groups.Length).Should().AllBeEquivalentTo(2);
        }
    }

    [Fact]
    public void PhaseDrawn_round_trips_its_PrescribedBy_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent(prescribedBy: "CD");

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().Contain("\"prescribedBy\":\"CD\"");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<PhaseDrawn>().Which.PrescribedBy.Should().Be("CD");
    }

    [Fact]
    public void Legacy_PhaseDrawn_payload_without_PrescribedBy_deserialises_to_null()
    {
        // WhenWritingNull omits the property, so a prescribedBy-less event keeps the stored byte shape.
        CompetitionEvent drawn = SamplePhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().NotContain("prescribedBy");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);

        reread.Should().BeOfType<PhaseDrawn>().Which.PrescribedBy.Should().BeNull();
    }

    // Warnings round-trip, and a payload without them still reads on both stores.

    [Fact]
    public void PhaseDrawn_round_trips_its_Warnings_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent() with
        {
            Warnings =
            [
                new Advisory(
                    "prescribeDraw.groupBelowClassMinimum",
                    "Round 1, group 1: the group has 5 member(s), smaller than the class's SHOULD-level minimum group size (6); scheduled with a recorded warning."),
            ],
        };

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().Contain("groupBelowClassMinimum");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<PhaseDrawn>().Which.Warnings.Should().Equal(
            ((PhaseDrawn)drawn).Warnings);
    }

    [Fact]
    public void Legacy_PhaseDrawn_payload_without_Warnings_deserialises_to_null_and_folds_to_empty()
    {
        // Warnings is nullable so a payload without the property reads back; the fold makes it empty.
        CompetitionEvent drawn = SamplePhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().NotContain("warnings");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);

        reread.Should().BeOfType<PhaseDrawn>().Which.Warnings.Should().BeNull();

        var folded = Competition.Create(SampleCreatedEvent()).Apply((PhaseDrawn)reread);
        folded.Phases.Single().Warnings.Should().BeEmpty();
    }

    // A group's kind is written on every group, so a payload without one is
    // built by removing it from the serialised JSON.

    [Fact]
    public void Legacy_ReflightGroupAppended_payload_without_group_kind_deserialises_and_folds_to_Reflight()
    {
        var appended = new ReflightGroupAppended(
            0, 1, 1,
            new Group { Id = GroupId.New(), Ordinal = 3, CompetitorRefs = [CompetitorId.New(), CompetitorId.New()] },
            "Mid-air collision",
            DateTimeOffset.UtcNow);

        var legacyJson = WithoutGroupKinds(JsonSerializer.Serialize<CompetitionEvent>(appended, SoarscoreEventJson.Options));

        legacyJson.Should().NotContain("\"kind\"");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(legacyJson, SoarscoreEventJson.Options);
        var folded = Competition.Create(SampleCreatedEvent())
            .Apply(SamplePhaseDrawnEvent())
            .Apply((ReflightGroupAppended)reread!);

        folded.Phases.Single().Rounds.Single(r => r.Ordinal == 1).TaskRounds.Single().Groups
            .Single(g => g.Ordinal == 3).Kind.Should().Be(GroupKind.Reflight);
    }

    [Fact]
    public void Legacy_PhaseDrawn_payload_without_group_kind_folds_its_groups_to_Draw()
    {
        var drawn = SamplePhaseDrawnEvent();

        var legacyJson = WithoutGroupKinds(JsonSerializer.Serialize<CompetitionEvent>(drawn, SoarscoreEventJson.Options));

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(legacyJson, SoarscoreEventJson.Options);
        var folded = Competition.Create(SampleCreatedEvent()).Apply((PhaseDrawn)reread!);

        folded.Phases.Single().Rounds.SelectMany(r => r.TaskRounds).SelectMany(t => t.Groups)
            .Select(g => g.Kind).Should().AllBeEquivalentTo(GroupKind.Draw);
    }

    /// <summary>Removes "kind" from every group object (the only objects carrying competitorRefs).</summary>
    private static string WithoutGroupKinds(string json)
    {
        var node = JsonNode.Parse(json)!;
        RemoveGroupKinds(node);
        return node.ToJsonString();
    }

    private static void RemoveGroupKinds(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj when obj.ContainsKey("competitorRefs"):
                obj.Remove("kind");
                break;
            case JsonObject obj:
                foreach (var child in obj.Select(property => property.Value))
                {
                    RemoveGroupKinds(child);
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    RemoveGroupKinds(child);
                }

                break;
        }
    }

    // A draw advisory has no Subjects: the payload must carry no "subjects" (never []).

    [Fact]
    public void Advisory_without_Subjects_omits_the_property_from_event_JSON()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent() with
        {
            Warnings = [new Advisory("prescribeDraw.groupBelowClassMinimum", "Group too small.")],
        };

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().Contain("groupBelowClassMinimum");
        json.Should().NotContain("subjects");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<PhaseDrawn>().Which.Warnings!.Single().Subjects.Should().BeNull();
    }

    [Fact]
    public void Advisory_with_a_Subject_round_trips_the_labelled_tuple()
    {
        var competitorId = Guid.CreateVersion7();
        CompetitionEvent drawn = SamplePhaseDrawnEvent() with
        {
            Warnings =
            [
                new Advisory(
                    "protectScoringTeam.memberSkippedWithdrawn",
                    "Competitor #4 has withdrawn, so was not kept apart.",
                    [new AdvisorySubject("competitor", competitorId)]),
            ],
        };

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().Contain(
            $"{{\"kind\":\"competitor\",\"id\":\"{competitorId}\"}}");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        var subject = reread.Should().BeOfType<PhaseDrawn>().Which.Warnings!.Single().Subjects!.Single();
        subject.Kind.Should().Be("competitor");
        subject.Id.Should().Be(competitorId);
    }

    private static ParameterBinding SampleParameterBinding(
        MeasuredValue value, DateTimeOffset? at = null, int? phaseOrdinal = null, int? roundOrdinal = null) =>
        new()
        {
            ParameterName = "minPerGroup",
            BoundValue = value,
            By = "CD",
            At = at ?? DateTimeOffset.UtcNow,
            PhaseOrdinal = phaseOrdinal,
            RoundOrdinal = roundOrdinal,
        };

    [Fact]
    public void ParameterBound_event_round_trips_through_SoarscoreEventJson_byte_for_byte_for_Number()
    {
        CompetitionEvent bound = new ParameterBound(SampleParameterBinding(MeasuredValue.Of(4m)));

        var json = JsonSerializer.Serialize(bound, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<ParameterBound>();
    }

    [Fact]
    public void ParameterBound_event_round_trips_through_SoarscoreEventJson_byte_for_byte_for_Flag()
    {
        CompetitionEvent bound = new ParameterBound(SampleParameterBinding(MeasuredValue.Of(true)));

        var json = JsonSerializer.Serialize(bound, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<ParameterBound>();
    }

    [Fact]
    public void ParameterBound_event_with_round_scope_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        // The PhaseOrdinal/RoundOrdinal scope of a parameter binding.
        CompetitionEvent bound = new ParameterBound(SampleParameterBinding(MeasuredValue.Of(420m), phaseOrdinal: 0, roundOrdinal: 3));

        var json = JsonSerializer.Serialize(bound, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        var rereadBound = reread.Should().BeOfType<ParameterBound>().Subject;
        rereadBound.Binding.PhaseOrdinal.Should().Be(0);
        rereadBound.Binding.RoundOrdinal.Should().Be(3);
    }

    // Task-round lifecycle events: an unregistered or mistyped $kind alias fails at runtime on both
    // backends, so the discriminator is asserted as well as the round trip.

    [Fact]
    public void TaskRoundCompleted_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent completed = new TaskRoundCompleted(0, 3, 1, DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(completed, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"taskRoundCompleted\"");
        reemitted.Should().Be(json);
        reread.Should().BeOfType<TaskRoundCompleted>().Which.Should().Be(completed);
    }

    [Fact]
    public void TaskRoundAnnulled_round_trips_its_Reason_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent annulled = new TaskRoundAnnulled(0, 3, 1, "Winch failure affected group 2", DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(annulled, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"taskRoundAnnulled\"");
        reemitted.Should().Be(json);
        reread.Should().BeOfType<TaskRoundAnnulled>().Which.Should().Be(annulled);
    }

    [Fact]
    public void TaskRoundReopened_round_trips_its_Reason_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent reopened = new TaskRoundReopened(0, 3, 1, "Late score from group 1", DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(reopened, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"taskRoundReopened\"");
        reemitted.Should().Be(json);
        reread.Should().BeOfType<TaskRoundReopened>().Which.Should().Be(reopened);
    }

    // Draw-acceptance events: discriminator and payload, since an unregistered alias fails at runtime.

    [Fact]
    public void DrawAccepted_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent accepted = new DrawAccepted(0, DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(accepted, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"drawAccepted\"");
        reemitted.Should().Be(json);
        reread.Should().BeOfType<DrawAccepted>().Which.Should().Be(accepted);
    }

    [Fact]
    public void DrawRejected_round_trips_its_Reason_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent rejected = new DrawRejected(0, "Late entrant not in the field", DateTimeOffset.UtcNow);

        var json = JsonSerializer.Serialize(rejected, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"drawRejected\"");
        reemitted.Should().Be(json);
        reread.Should().BeOfType<DrawRejected>().Which.Should().Be(rejected);
    }

    [Fact]
    public void Finalised_event_round_trips_with_decimal_aggregate_as_a_json_string()
    {
        var finalisation = new Finalisation
        {
            Scope = FinalisationScope.Competition,
            Revision = 1,
            By = "CD",
            At = DateTimeOffset.UtcNow,
            DeclaredResults =
            [
                new DeclaredResult
                {
                    CompetitorRef = CompetitorId.New(),
                    Aggregate = 599.9999999m,
                    Placing = 1,
                    Promoted = true,
                },
            ],
        };
        CompetitionEvent finalised = new Finalised(finalisation);

        var json = JsonSerializer.Serialize(finalised, SoarscoreEventJson.Options);

        json.Should().Contain("\"aggregate\":\"599.9999999\"");

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);
        reemitted.Should().Be(json);
    }

    private static Finalisation SampleFinalisation() => new()
    {
        Scope = FinalisationScope.Competition,
        Revision = 1,
        By = "CD",
        At = DateTimeOffset.UtcNow,
        DeclaredResults = [new DeclaredResult { CompetitorRef = CompetitorId.New(), Aggregate = 1000m, Placing = 1, Promoted = false }],
    };

    [Fact]
    public void Finalised_event_with_a_below_minimum_reason_round_trips_with_the_minimum_as_a_string()
    {
        CompetitionEvent finalised = new Finalised(SampleFinalisation() with
        {
            BelowMinimumReason = "Rain stopped play after round 3",
            UnmetMinima = [new UnmetMinimum { PhaseOrdinal = 0, Minimum = ValidityMinimum.MinRounds, Required = 4m, Achieved = 3 }],
        });

        var json = JsonSerializer.Serialize(finalised, SoarscoreEventJson.Options);

        json.Should().Contain("\"MinRounds\"");
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options)
            .Should().BeOfType<Finalised>().Subject.Finalisation;
        reread.BelowMinimumReason.Should().Be("Rain stopped play after round 3");
        reread.UnmetMinima.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new UnmetMinimum { PhaseOrdinal = 0, Minimum = ValidityMinimum.MinRounds, Required = 4m, Achieved = 3 });
        JsonSerializer.Serialize(JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options), SoarscoreEventJson.Options)
            .Should().Be(json);
    }

    [Fact]
    public void A_Finalised_event_written_before_the_below_minimum_fields_loads_with_no_reason_and_no_unmet_minima()
    {
        CompetitionEvent finalised = new Finalised(SampleFinalisation());
        var node = JsonNode.Parse(JsonSerializer.Serialize(finalised, SoarscoreEventJson.Options))!.AsObject();
        var finalisationNode = node.First(p => p.Value is JsonObject o && o.ContainsKey("scope")).Value!.AsObject();
        foreach (var key in finalisationNode.Select(p => p.Key)
            .Where(k => k.Equals("belowMinimumReason", StringComparison.OrdinalIgnoreCase) || k.Equals("unmetMinima", StringComparison.OrdinalIgnoreCase))
            .ToList())
        {
            finalisationNode.Remove(key);
        }

        var reread = JsonSerializer.Deserialize<CompetitionEvent>(node.ToJsonString(), SoarscoreEventJson.Options)
            .Should().BeOfType<Finalised>().Subject.Finalisation;

        reread.BelowMinimumReason.Should().BeNull();
        reread.UnmetMinima.IsDefault.Should().BeFalse();
        reread.UnmetMinima.Should().BeEmpty();
    }

    // GroupSpotsAssigned: discriminator and payload, since an unregistered alias fails at runtime.

    private static GroupSpotsAssigned SampleGroupSpotsAssignedEvent()
    {
        var groupRef = GroupId.New();
        return new GroupSpotsAssigned(
            PhaseOrdinal: 0,
            RoundOrdinal: 1,
            TaskRoundOrdinal: 1,
            GroupRef: groupRef,
            Spots:
            [
                new GroupSpot(CompetitorId.New(), 3),
                new GroupSpot(CompetitorId.New(), 1),
                new GroupSpot(CompetitorId.New(), 2),
            ],
            At: DateTimeOffset.UtcNow);
    }

    [Fact]
    public void GroupSpotsAssigned_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        var assigned = SampleGroupSpotsAssignedEvent();
        CompetitionEvent @event = assigned;

        var json = JsonSerializer.Serialize(@event, SoarscoreEventJson.Options);
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"groupSpotsAdded\"");
        reemitted.Should().Be(json);

        // Field by field: ImmutableArray equality is by reference.
        var rereadAssigned = reread.Should().BeOfType<GroupSpotsAssigned>().Subject;
        rereadAssigned.PhaseOrdinal.Should().Be(assigned.PhaseOrdinal);
        rereadAssigned.RoundOrdinal.Should().Be(assigned.RoundOrdinal);
        rereadAssigned.TaskRoundOrdinal.Should().Be(assigned.TaskRoundOrdinal);
        rereadAssigned.GroupRef.Should().Be(assigned.GroupRef);
        rereadAssigned.At.Should().Be(assigned.At);
        rereadAssigned.Spots.ToArray().Should().Equal([.. assigned.Spots]);
    }

    // Group.Spots is not required, so a PhaseDrawn payload without it reads back as unassigned.
    // The legacy shape is made by stripping the property from a fresh serialisation.

    [Fact]
    public void Legacy_PhaseDrawn_payload_without_spots_deserialises_with_empty_spots()
    {
        CompetitionEvent drawn = SamplePhaseDrawnEvent();

        var json = JsonSerializer.Serialize(drawn, SoarscoreEventJson.Options);

        json.Should().Contain("\"spots\":[]");
        var legacyJson = json.Replace(",\"spots\":[]", string.Empty, StringComparison.Ordinal);
        legacyJson.Should().NotContain("spots");

        var reread = (PhaseDrawn)JsonSerializer.Deserialize<CompetitionEvent>(legacyJson, SoarscoreEventJson.Options)!;

        foreach (var round in reread.Rounds)
        {
            foreach (var taskRound in round.TaskRounds)
            {
                foreach (var group in taskRound.Groups)
                {
                    group.Spots.Should().BeEmpty();
                }
            }
        }
    }

    private static InstrumentDeclaration SampleDeclaration() =>
        new()
        {
            Instruments =
            [
                new DeclaredInstrument
                {
                    Instrument = "nz-f3j-side",
                    Metric = "landingDistance",
                    Scale = new ReadingScale
                    {
                        Unit = "m",
                        Marks = [new ScaleMark(0.2m, 100m), new ScaleMark(15m, 30m)],
                        OffScaleReading = 0m,
                    },
                },
            ],
            By = "CD Jane",
            At = DateTimeOffset.UtcNow,
        };

    [Fact]
    public void InstrumentsDeclared_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent declared = new InstrumentsDeclared(SampleDeclaration());

        var json = JsonSerializer.Serialize(declared, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"instrumentsDeclared\"");
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<InstrumentsDeclared>();
    }

    [Fact]
    public void InstrumentDeclarationCorrected_round_trips_through_SoarscoreEventJson_byte_for_byte()
    {
        CompetitionEvent corrected = new InstrumentDeclarationCorrected(
            new InstrumentDeclarationCorrection
            {
                Instruments = [],
                Reason = "the tapes never arrived",
                By = "CD Jane",
                At = DateTimeOffset.UtcNow,
            });

        var json = JsonSerializer.Serialize(corrected, SoarscoreEventJson.Options);

        json.Should().Contain("\"$kind\":\"instrumentDeclarationCorrected\"");
        var reread = JsonSerializer.Deserialize<CompetitionEvent>(json, SoarscoreEventJson.Options);
        var reemitted = JsonSerializer.Serialize(reread, SoarscoreEventJson.Options);

        reemitted.Should().Be(json);
        reread.Should().BeOfType<InstrumentDeclarationCorrected>();
    }
}
