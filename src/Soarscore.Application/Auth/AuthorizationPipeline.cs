// The Dispatcher consults this before resolving a handler; under none-mode it is unregistered.
// It fails closed (auth.policyMissing for an unlisted message) and never throws.

namespace Soarscore.Application.Auth;

/// <summary>One policy verdict — allowed, or denied with a stable code and a human message (the Result failure's shape).</summary>
public readonly record struct AuthzOutcome(bool Allowed, string? Code, string? Message)
{
    public static AuthzOutcome Allow() => new(true, null, null);

    public static AuthzOutcome Deny(string code, string message) => new(false, code, message);
}

/// <summary>
/// Policy for one kind of command. It takes the service provider so read-model lookups resolve
/// per call and policies stay stateless singletons.
/// </summary>
public interface ICommandPolicy
{
    Task<AuthzOutcome> AuthorizeAsync(object command, ICurrentUser user, IServiceProvider services, CancellationToken ct);
}

public interface IAuthorizationPipeline
{
    Task<AuthzOutcome> AuthorizeAsync(object message, CancellationToken cancellationToken);
}

/// <summary>
/// Applies the policy mapped to the message type to the current principal.
/// </summary>
public sealed class AuthorizationPipeline(ICurrentUser currentUser, IServiceProvider services) : IAuthorizationPipeline
{
    public async Task<AuthzOutcome> AuthorizeAsync(object message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!CommandPolicyTable.Table.TryGetValue(message.GetType(), out var policy))
        {
            return AuthzOutcome.Deny(
                "auth.policyMissing",
                $"No policy is registered for {message.GetType().Name} — the pipeline fails closed.");
        }

        return await policy.AuthorizeAsync(message, currentUser, services, cancellationToken);
    }
}
