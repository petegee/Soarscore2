// Per-request carrier for ICurrentUser, since DI cannot re-register a service per scope. An
// unbound scope is unauthenticated: it fails closed and never defaults to authority.

using Soarscore.Application.Auth;

namespace Soarscore.Api.Auth;

internal sealed class RequestCaller
{
    public ICurrentUser User { get; set; } = new AnonymousCurrentUser();
}
