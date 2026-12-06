using AwesomeAssertions;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Application.Tests.Queries.Competitions;

public class PenaltyEventLogSummaryTests
{
    [Theory]
    [InlineData(3, "Penalty recorded (TaskRound) against Steve Warner (#102): safetyZone, flight 3")]
    [InlineData(null, "Penalty recorded (TaskRound) against Steve Warner (#102): safetyZone")]
    public void A_declared_round_penalty_names_its_flight_only_when_it_has_one(int? flight, string expected)
    {
        var pilot = CompetitorId.New();
        var names = new EventLogNames(new Dictionary<CompetitorId, string> { [pilot] = "Steve Warner (#102)" });
        var penalty = new Penalty
        {
            InfractionType = "safetyZone",
            Scope = PenaltyScope.TaskRound,
            CompetitorRef = pilot,
            TaskRound = new TaskRoundCoordinate(0, 1, 1),
            FlightSequence = flight,
        };

        EventLogSummariser.Summarise(new PenaltyRecorded(penalty), names).Should().Be(expected);
    }
}
