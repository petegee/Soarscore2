// kanban/in-progress/per-task-group-sizes.md WI-2 — the wire contract of
// the additive TargetGroupSizes arm. The API binds /draw-phase with the Web
// JSON defaults (camelCase, Web options), so these tests deserialise the
// command the same way: an old payload without the arm must still bind with
// TargetGroupSizes null, and the pitfall cases (explicit null vs [null] vs
// []) must each bind distinctly — record-level decide tests bypass JSON,
// so this is what pins the DrawPhase.cs:13-21 boundary convention against a
// null-conflation regression.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class DrawPhaseJsonTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    private const string CompetitionGuid = "2f1c6a5e-0000-4000-8000-000000000001";

    private static string Payload(string sizesArm) =>
        "{ \"competitionId\": { \"value\": \"" + CompetitionGuid + "\" }, \"rounds\": 1" + sizesArm + " }";

    [Fact]
    public void An_old_payload_without_the_arm_deserialises_with_TargetGroupSizes_null()
    {
        var command = JsonSerializer.Deserialize<DrawPhase>(Payload(""), WebOptions)!;

        command.Rounds.Should().Be(1);
        command.TaskRefs.Should().BeNull();
        command.TargetGroupSize.Should().BeNull();
        command.TargetGroupSizes.Should().BeNull();
    }

    [Fact]
    public void An_explicit_null_arm_deserialises_null_like_the_omitted_arm()
    {
        var command = JsonSerializer.Deserialize<DrawPhase>(Payload(", \"targetGroupSizes\": null"), WebOptions)!;

        command.TargetGroupSizes.Should().BeNull();
    }

    [Fact]
    public void A_single_null_entry_deserialises_as_a_supplied_one_element_null_list()
    {
        // [null] on a 1-round single-task phase is a supplied list: it is
        // length-checked and falls back to the class minimum — NOT the same
        // as omitted.
        var command = JsonSerializer.Deserialize<DrawPhase>(Payload(", \"targetGroupSizes\": [null]"), WebOptions)!;

        command.TargetGroupSizes.Should().NotBeNull();
        command.TargetGroupSizes.Should().ContainSingle().Which.Should().BeNull();
    }

    [Fact]
    public void An_empty_array_deserialises_as_a_supplied_empty_list()
    {
        // [] is a supplied list and hits the count check downstream.
        var command = JsonSerializer.Deserialize<DrawPhase>(Payload(", \"targetGroupSizes\": []"), WebOptions)!;

        command.TargetGroupSizes.Should().NotBeNull();
        command.TargetGroupSizes.Should().BeEmpty();
    }

    [Fact]
    public void A_round_major_array_deserialises_one_nullable_entry_per_task_round()
    {
        var command = JsonSerializer.Deserialize<DrawPhase>(Payload(", \"targetGroupSizes\": [null, 3, null]"), WebOptions)!;

        command.TargetGroupSizes.Should().NotBeNull();
        command.TargetGroupSizes.Should().Equal(null, 3, null);
    }
}
