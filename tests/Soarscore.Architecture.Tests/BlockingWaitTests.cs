using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Soarscore.ArchitectureTests;

/// <summary>Production code never blocks a thread on a task, except where it must start the store.</summary>
public sealed class BlockingWaitTests
{
    // The store is built synchronously at start-up, before the first request.
    private const string StartUpException = "src/Soarscore.Infrastructure/FisherConfig.cs";

    [Fact]
    public void Production_code_does_not_block_on_tasks() =>
        RepoScan.Report(Hits().Where(hit => !hit.StartsWith(StartUpException + ":", StringComparison.Ordinal))).Should().BeEmpty();

    [Fact]
    public void The_exception_is_the_one_file_that_blocks()
    {
        var files = Hits().Select(hit => hit[..hit.IndexOf(':', StringComparison.Ordinal)]).Distinct().ToList();

        files.Should().Equal(StartUpException);
    }

    [Theory]
    [InlineData("class A { void M(System.Threading.Tasks.Task t) => t.Wait(); }")]
    [InlineData("class A { void M(Task t) => t.Wait(5); }")]
    [InlineData("class A { void M(Task a, Task b) => Task.WaitAll(a, b); }")]
    [InlineData("class A { void M(Task a) => System.Threading.Tasks.Task.WaitAny(a); }")]
    [InlineData("class A { void M(Task t) => t.GetAwaiter().GetResult(); }")]
    [InlineData("class A { int M(Task<int> t) => t.ConfigureAwait(false).GetAwaiter().GetResult(); }")]
    public void Catches(string source) => Blocking(RepoScan.Parse(source)).Should().ContainSingle();

    [Theory]
    [InlineData("class A { int M(Task<int> t) => t.Result; }")]
    [InlineData("class A { async Task M(Task t) => await t; }")]
    [InlineData("""class A { string s = "t.Wait()"; /* Task.WaitAll(a) */ object M(Task t) => t.WaitAsync(default); }""")]
    [InlineData("class A { void M(Lazy<int> l) => l.GetAwaiter(); }")]
    public void Ignores(string source) => Blocking(RepoScan.Parse(source)).Should().BeEmpty();

    private static IEnumerable<string> Hits() =>
        RepoScan.Sources("src").SelectMany(path => Blocking(RepoScan.Parse(File.ReadAllText(path)))
            .Select(node => $"{RepoScan.Relative(path)}:{RepoScan.Line(node.GetLocation())} {node}"));

    private static IEnumerable<SyntaxNode> Blocking(SyntaxNode root) =>
        root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(call => call.Expression is MemberAccessExpressionSyntax access && IsBlocking(access));

    private static bool IsBlocking(MemberAccessExpressionSyntax access) => access.Name.Identifier.Text switch
    {
        "Wait" => true,
        "WaitAll" or "WaitAny" => access.Expression.ToString().Split('.')[^1] == "Task",
        "GetResult" => access.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax inner }
            && inner.Name.Identifier.Text == "GetAwaiter",
        _ => false,
    };
}
