// Config-listed emails whose holders become Organiser at sign-in or link. Empty by default;
// Composition binds it, as Application never reads configuration.

namespace Soarscore.Application.Auth;

public sealed record AuthBootstrap(IReadOnlyList<string> OrganiserEmails);
