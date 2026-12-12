// Carries the raw bearer token, set per request by Api middleware, for the /userinfo
// fallback. In Application so Infrastructure need not depend on Api; null means no bearer.
namespace Soarscore.Application.Auth;

public sealed class CallerAccessToken
{
    public string? Token { get; set; }
}
