// Result<T> — kanban/completed/command-side-steel-thread-plan.md WI-3,
// LADR-0003 "Result type".
//
// Lives in Domain, not Application: WI-4's decide functions (Person.Register
// etc.) return it, and Domain cannot reference Application (LADR-0003
// "Project layout"). Hand-rolled rather than a library (LanguageExt would add
// a second language in the codebase; CSharpFunctionalExtensions is defensible
// but unnecessary at this size).
//
// Total and non-throwing: a decide function or handler always returns one of
// exactly two states and never throws to signal a domain-level failure — the
// only throw in this file guards a caller reading .Value/.Error off the wrong
// branch, which is a programming error, not a domain outcome.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain;

/// <summary>
/// One validation failure. LADR-0002 §4: "Defect renders as an API error
/// body — check identity, path into the document, and a message naming the
/// construct." <see cref="Code"/> is that check identity; the sixteen adoption
/// checks (LADR-0003 "Validate()", out of scope for this thread) are its first
/// real producer. <see cref="Result{T}"/> carries a list of these so that
/// thread can return every failure it finds, not just the first.
/// </summary>
public sealed record Defect(string Code, string Path, string Message);

/// <summary>
/// <para>Success carries a <typeparamref name="T"/>; failure carries a stable,
/// machine-readable <see cref="Code"/>, a human <see cref="Message"/>, and the
/// <see cref="Defects"/> a validation failure needs to report more than one
/// problem at once. Never both, never neither.</para>
/// <para>Success may additionally carry <see cref="Advisories"/>: audit-only
/// warnings recorded alongside the outcome (kanban/in-progress
/// /should-level-minima-warn-dont-refuse.md WI-2 — a SHOULD-level draw
/// minimum prescribed through, not refused). Empty (never null) on failure
/// and on every pre-existing success path; the outcome stays binary.</para>
/// </summary>
public readonly struct Result<T> : IEquatable<Result<T>>
{
    private readonly T? value;

    private Result(bool isSuccess, T? value, string? code, string? message, IReadOnlyList<Defect> defects, IReadOnlyList<Advisory> advisories)
    {
        IsSuccess = isSuccess;
        this.value = value;
        Code = code;
        Message = message;
        Defects = defects;
        Advisories = advisories;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    /// <summary>Failure only. Null on success.</summary>
    public string? Code { get; }

    /// <summary>Failure only. Null on success.</summary>
    public string? Message { get; }

    /// <summary>Failure only. Empty (never null) on success.</summary>
    public IReadOnlyList<Defect> Defects { get; }

    /// <summary>Success only. Empty (never null) on failure and on every path that predates advisories.</summary>
    public IReadOnlyList<Advisory> Advisories { get; }

    /// <summary>Throws if <see cref="IsFailure"/> — read <see cref="IsSuccess"/> first, or use <see cref="Match{TResult}"/>.</summary>
    public T Value => IsSuccess
        ? this.value!
        : throw new InvalidOperationException($"Result is a failure ({Code}): {Message}");

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types",
        Justification = "Typed-factory idiom on the Result<T> discriminated result type: Success/Failure construct the union itself, so a non-generic factory class would move them away from the type they construct.")]
    public static Result<T> Success(T value, IReadOnlyList<Advisory>? advisories = null) =>
        new(true, value, null, null, [], advisories ?? []);

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types",
        Justification = "Typed-factory idiom on the Result<T> discriminated result type: Success/Failure construct the union itself, so a non-generic factory class would move them away from the type they construct.")]
    public static Result<T> Failure(string code, string message, IReadOnlyList<Defect>? defects = null) =>
        new(false, default, code, message, defects ?? [], []);

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<Result<T>, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return IsSuccess ? onSuccess(this.value!) : onFailure(this);
    }

    public bool Equals(Result<T> other) =>
        IsSuccess == other.IsSuccess
        && EqualityComparer<T?>.Default.Equals(this.value, other.value)
        && Code == other.Code
        && Message == other.Message
        && (Defects ?? []).SequenceEqual(other.Defects ?? [])
        && (Advisories ?? []).SequenceEqual(other.Advisories ?? []);

    public override bool Equals(object? obj) => obj is Result<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = HashCode.Combine(IsSuccess, this.value, Code, Message);
        foreach (var defect in Defects ?? [])
            hash = HashCode.Combine(hash, defect);
        foreach (var advisory in Advisories ?? [])
            hash = HashCode.Combine(hash, advisory);
        return hash;
    }

    public static bool operator ==(Result<T> left, Result<T> right) => left.Equals(right);

    public static bool operator !=(Result<T> left, Result<T> right) => !left.Equals(right);
}
