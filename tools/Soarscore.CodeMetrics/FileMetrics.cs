using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soarscore.CodeMetrics;

/// <summary>What the ratchet records per file.</summary>
/// <param name="Cyclomatic">Cyclomatic complexity of the file's worst member.</param>
/// <param name="Lines">Non-blank lines in the file.</param>
internal readonly record struct FileMetrics(int Cyclomatic, int Lines)
{
    // A member belongs to the file whose source text declares it, so a partial
    // type is measured file by file. Members are methods, constructors,
    // operators, accessors with a body, expression-bodied properties and
    // indexers, and the file's top-level statements taken together. Lambdas and
    // local functions count towards the member that contains them.
    public static FileMetrics Measure(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        var worst = Members(root).Select(Complexity).DefaultIfEmpty(1).Max();
        return new FileMetrics(worst, CountNonBlankLines(source));
    }

    private static IEnumerable<IReadOnlyList<SyntaxNode>> Members(SyntaxNode root)
    {
        var nodes = root.DescendantNodes().ToList();
        foreach (var node in nodes.Where(IsBodiedMember))
        {
            yield return [node];
        }

        var topLevel = nodes.OfType<GlobalStatementSyntax>().Cast<SyntaxNode>().ToList();
        if (topLevel.Count > 0)
        {
            yield return topLevel;
        }
    }

    private static bool IsBodiedMember(SyntaxNode node) => node switch
    {
        BaseMethodDeclarationSyntax method => method.Body is not null || method.ExpressionBody is not null,
        AccessorDeclarationSyntax accessor => accessor.Body is not null || accessor.ExpressionBody is not null,
        PropertyDeclarationSyntax property => property.ExpressionBody is not null,
        IndexerDeclarationSyntax indexer => indexer.ExpressionBody is not null,
        _ => false,
    };

    // Cyclomatic complexity is one plus the decision points below: branches,
    // loops, each non-default case label and switch-expression arm, catch
    // clauses, ?:, &&, ||, ??, ??=, ?. and the and/or pattern combinators.
    private static int Complexity(IReadOnlyList<SyntaxNode> member) =>
        1 + member.Sum(node => node.DescendantNodesAndSelf().Count(IsDecisionPoint));

    private static readonly HashSet<SyntaxKind> DecisionKinds =
    [
        SyntaxKind.IfStatement,
        SyntaxKind.WhileStatement,
        SyntaxKind.DoStatement,
        SyntaxKind.ForStatement,
        SyntaxKind.ForEachStatement,
        SyntaxKind.ForEachVariableStatement,
        SyntaxKind.CaseSwitchLabel,
        SyntaxKind.CasePatternSwitchLabel,
        SyntaxKind.SwitchExpressionArm,
        SyntaxKind.CatchClause,
        SyntaxKind.ConditionalExpression,
        SyntaxKind.LogicalAndExpression,
        SyntaxKind.LogicalOrExpression,
        SyntaxKind.CoalesceExpression,
        SyntaxKind.CoalesceAssignmentExpression,
        SyntaxKind.ConditionalAccessExpression,
        SyntaxKind.AndPattern,
        SyntaxKind.OrPattern,
    ];

    private static bool IsDecisionPoint(SyntaxNode node) => DecisionKinds.Contains(node.Kind());

    private static int CountNonBlankLines(string source) =>
        source.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line));
}
