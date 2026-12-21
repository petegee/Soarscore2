using AwesomeAssertions;
using Soarscore.Domain.Competitions;
using Xunit;

namespace Soarscore.Domain.Tests;

/// <summary>Two results are equal only when outcome, value, code, message, defects and advisories all match.</summary>
public class ResultEqualityTests
{
    private static readonly Defect DefectA = new("c.a", "$.a", "a");
    private static readonly Defect DefectB = new("c.b", "$.b", "b");
    private static readonly Advisory AdvisoryA = new("w.a", "a");
    private static readonly Advisory AdvisoryB = new("w.b", "b");

    private static Result<int> Failed(string code = "x", string message = "m", params Defect[] defects) =>
        Result<int>.Failure(code, message, defects);

    private static void AssertDiffer(Result<int> left, Result<int> right)
    {
        left.Equals(right).Should().BeFalse();
        left.Equals((object)right).Should().BeFalse();
        (left == right).Should().BeFalse();
        (left != right).Should().BeTrue();
    }

    [Fact]
    public void Results_differing_only_in_value_or_only_in_message_do_not_all_share_one_hash_code()
    {
        HashesOf(Result<int>.Success(1), Result<int>.Success(2), Result<int>.Success(3)).Should().HaveCountGreaterThan(1);
        HashesOf(Failed("x", "m1"), Failed("x", "m2"), Failed("x", "m3")).Should().HaveCountGreaterThan(1);
        HashesOf(Failed("c1"), Failed("c2"), Failed("c3")).Should().HaveCountGreaterThan(1);
    }

    private static int[] HashesOf(params Result<int>[] results) =>
        [.. results.Select(r => r.GetHashCode()).Distinct()];

    [Fact]
    public void Identical_successes_are_equal_in_every_comparison_form()
    {
        var left = Result<int>.Success(4, [AdvisoryA]);
        var right = Result<int>.Success(4, [AdvisoryA]);

        left.Equals(right).Should().BeTrue();
        left.Equals((object)right).Should().BeTrue();
        (left == right).Should().BeTrue();
        (left != right).Should().BeFalse();
        left.GetHashCode().Should().Be(right.GetHashCode());
    }

    [Fact]
    public void Identical_failures_are_equal_in_every_comparison_form()
    {
        var left = Failed("x", "m", DefectA, DefectB);
        var right = Failed("x", "m", DefectA, DefectB);

        left.Equals(right).Should().BeTrue();
        (left == right).Should().BeTrue();
        (left != right).Should().BeFalse();
        left.GetHashCode().Should().Be(right.GetHashCode());
    }

    [Fact]
    public void A_result_is_not_equal_to_a_different_type()
    {
        object text = "1";

        Result<int>.Success(1).Equals(text).Should().BeFalse();
    }

    [Fact]
    public void Results_differing_in_exactly_one_part_are_unequal()
    {
        AssertDiffer(Result<int>.Success(1), Failed());
        AssertDiffer(Result<int>.Success(1), Result<int>.Success(2));
        AssertDiffer(Result<int>.Success(1, [AdvisoryA]), Result<int>.Success(1, [AdvisoryB]));
        AssertDiffer(Result<int>.Success(1, [AdvisoryA]), Result<int>.Success(1));
        AssertDiffer(Failed(), Failed("y"));
        AssertDiffer(Failed(), Failed(message: "n"));
        AssertDiffer(Failed(defects: DefectA), Failed(defects: DefectB));
        AssertDiffer(Failed(defects: DefectA), Failed());
    }

    [Fact]
    public void Defects_and_advisories_compare_in_order()
    {
        AssertDiffer(Failed("x", "m", DefectA, DefectB), Failed("x", "m", DefectB, DefectA));
        AssertDiffer(Result<int>.Success(1, [AdvisoryA, AdvisoryB]), Result<int>.Success(1, [AdvisoryB, AdvisoryA]));
    }

    [Fact]
    public void A_default_result_equals_another_default_result()
    {
        default(Result<int>).Equals(default).Should().BeTrue();
        default(Result<int>).GetHashCode().Should().Be(default(Result<int>).GetHashCode());
    }
}
