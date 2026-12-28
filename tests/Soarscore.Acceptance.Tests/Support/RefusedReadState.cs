// The response a shared "refused as not signed in" step asserts on, whichever read produced it.

namespace Soarscore.Acceptance.Tests.Support;

public sealed class RefusedReadState
{
    public HttpResponseMessage? Response { get; set; }
}
