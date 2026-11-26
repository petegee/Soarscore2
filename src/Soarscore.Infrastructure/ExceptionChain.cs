namespace Soarscore.Infrastructure;

internal static class ExceptionChain
{
    /// <summary>The exception followed by each of its inner exceptions, outermost first.</summary>
    public static IEnumerable<Exception> SelfAndInner(this Exception exception) =>
        exception.InnerException is { } inner ? inner.SelfAndInner().Prepend(exception) : [exception];
}
