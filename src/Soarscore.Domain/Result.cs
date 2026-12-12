// Result<T> lives in Domain because decide functions return it. It never throws to signal a domain
// failure; the only throw guards reading Value or Error off the wrong branch.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Domain.Competitions;

namespace Soarscore.Domain;

/// <summary>
/// One validation failure: the check's identity, the path into the document and a message naming
/// the construct. A result carries a list so that every failure can be returned.
/// </summary>
public sealed record Defect(string Code, string Path, string Message);

/// <summary>
/// <para>Success carries a <typeparamref name="T"/> (plus audit-only <see cref="Advisories"/>);
/// failure carries <see cref="Code"/>, <see cref="Message"/> and <see cref="Defects"/>.</para>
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
