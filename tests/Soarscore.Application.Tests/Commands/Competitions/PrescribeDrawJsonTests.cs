// kanban/in-progress/ss_multi-task-round-draws.md WI-3 — the wire contract
// of the additive TaskRounds arm. The API binds /prescribe-draw with the Web
// JSON defaults (camelCase, Web options), so these tests deserialise the
// command the same way: an old {taskRef, groups} payload must still bind with
// TaskRounds null, and the new arm must bind one PrescribedTaskRound per
// task-round.

using System.Text.Json;
using AwesomeAssertions;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Application.Tests.Commands.Competitions;

public class PrescribeDrawJsonTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    private const string CompetitionGuid = "2f1c6a5e-0000-4000-8000-000000000001";

    [Fact]
    public void An_old_single_task_payload_deserialises_with_TaskRounds_null()
    {
        var json = $$"""
            {
              "competitionId": { "value": "{{CompetitionGuid}}" },
              "rounds": [
                {
                  "taskRef": "D",
                  "groups": [
                    { "competitors": [ { "value": "00000000-0000-4000-8000-00000000000a" }, { "value": "00000000-0000-4000-8000-00000000000b" } ] }
                  ]
                }
              ],
              "by": "CD"
            }
            """;

        var command = JsonSerializer.Deserialize<PrescribeDraw>(json, WebOptions)!;

        command.Rounds.Should().HaveCount(1);
        command.Rounds[0].TaskRef.Should().Be("D");
        command.Rounds[0].TaskRounds.Should().BeNull();
        command.Rounds[0].Groups.Should().HaveCount(1);
        command.Rounds[0].Groups[0].Competitors.Should().HaveCount(2);
    }

    [Fact]
    public void A_multi_task_payload_deserialises_one_PrescribedTaskRound_per_task_round()
    {
        var json = $$"""
            {
              "competitionId": { "value": "{{CompetitionGuid}}" },
              "rounds": [
                {
                  "groups": [],
                  "taskRounds": [
                    { "groups": [ { "competitors": [ { "value": "00000000-0000-4000-8000-00000000000a" }, { "value": "00000000-0000-4000-8000-00000000000b" } ] } ] },
                    { "groups": [ { "competitors": [ { "value": "00000000-0000-4000-8000-00000000000a" } ] } ] }
                  ]
                }
              ],
              "by": "CD"
            }
            """;

        var command = JsonSerializer.Deserialize<PrescribeDraw>(json, WebOptions)!;

        command.Rounds[0].TaskRef.Should().BeNull();
        command.Rounds[0].Groups.Should().BeEmpty();
        command.Rounds[0].TaskRounds.Should().HaveCount(2);
        command.Rounds[0].TaskRounds![0].Groups[0].Competitors.Should().HaveCount(2);
        command.Rounds[0].TaskRounds![1].Groups[0].Competitors.Should().HaveCount(1);
    }
}
