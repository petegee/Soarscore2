// Real access tokens carry no email claim, so sign-in asks the IdP's /userinfo with the
// caller's bearer token. No HTTP types here: Application is transport-blind.
namespace Soarscore.Application.Auth;

/// <summary>
/// The IdP's profile for the caller; its email counts only when
/// <see cref="EmailVerified"/> is true.
/// </summary>
public sealed record UserInfoResult(string? Email, bool EmailVerified, string? Name);

public interface IUserInfoProvider
{
    /// <summary>
    /// Null when there is no usable email (no token, no scope, no email claim). Throws
    /// <see cref="UserInfoLookupException"/> when the IdP cannot be asked or answers unusably.
    /// </summary>
    Task<UserInfoResult?> LookupAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The IdP could not be asked or answered unusably (502), unlike a null lookup.
/// </summary>
public sealed class UserInfoLookupException(string message, Exception? inner)
    : Exception(message, inner)
{
    public UserInfoLookupException()
        : this(string.Empty)
    {
    }

    public UserInfoLookupException(string message)
        : this(message, inner: null)
    {
    }
}
