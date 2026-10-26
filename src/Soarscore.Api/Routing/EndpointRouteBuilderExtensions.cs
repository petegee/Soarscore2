// The only routing surface exposed — kanban/completed/command-side-steel-thread-plan.md
// WI-8, LADR-0003 "Web / API host": Minimal APIs, MapCommand/MapQuery/MapBodilessCommand
// helpers only. Nothing in this project calls MapPost/MapGet/MapPut/etc. directly
// outside these three methods, so registering a non-GET/POST verb is not
// something a later contributor can do by accident — the WI-2 route-shape
// reflection test is the backstop that turns a slip into a failing build.

using Soarscore.Application;
using Soarscore.Domain;

namespace Soarscore.Api.Routing;

internal static class EndpointRouteBuilderExtensions
{
    /// <summary>POST — a Command. Binds <typeparamref name="TCommand"/> from the JSON body (never the query string).</summary>
    /// <remarks>
    /// Success convention (see <c>ToHttpResult</c>): the 200 body is the bare
    /// <typeparamref name="TResult"/> when there are no advisories, or the
    /// <c>{value, warnings}</c> envelope when there are (draw commands only).
    /// OpenAPI documents the bare <typeparamref name="TResult"/> shape; clients
    /// must accept both.
    /// </remarks>
    public static IEndpointRouteBuilder MapCommand<TCommand, TResult>(this IEndpointRouteBuilder endpoints, string path)
        where TCommand : ICommand<TResult>
    {
        WithResults<TResult>(endpoints.MapPost(path, async (TCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var result = await dispatcher.SendAsync(command, cancellationToken);
            return result.ToHttpResult();
        }));

        return endpoints;
    }

    /// <summary>
    /// POST — a bodiless Command. Binds <typeparamref name="TCommand"/> from the JSON
    /// body when one is sent, and defaults to a fresh instance when none is
    /// (ui_link-sign-in-empty-body: a missing body binds null for a nullable
    /// parameter instead of 400ing, so both an empty body and <c>{}</c> reach
    /// the handler). The <c>new()</c> constraint keeps this honest: only a
    /// command with no body fields can take this path.
    /// </summary>
    /// <remarks>
    /// The 502 documents /link-sign-in's IdP dependency
    /// (ui_production-oidc-sign-in.md): the /userinfo fallback fails the
    /// sign-in as auth.signIn.identityLookupFailed when the provider is
    /// unreachable. This helper is currently used only by /link-sign-in, so
    /// the declaration rides here rather than on the shared WithResults.
    /// </remarks>
    public static IEndpointRouteBuilder MapBodilessCommand<TCommand, TResult>(this IEndpointRouteBuilder endpoints, string path)
        where TCommand : ICommand<TResult>, new()
    {
        var builder = endpoints.MapPost(path, async (TCommand? command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var result = await dispatcher.SendAsync(command ?? new TCommand(), cancellationToken);
            return result.ToHttpResult();
        });
        WithResults<TResult>(builder);
        builder.ProducesProblem(StatusCodes.Status502BadGateway);

        return endpoints;
    }

    /// <summary>GET — a Query. Binds <typeparamref name="TQuery"/> from the query string via [AsParameters] (never a body).</summary>
    /// <remarks>
    /// Success convention: the 200 body is the bare <typeparamref name="TResult"/>
    /// (queries never carry advisories, so no envelope shape applies).
    /// </remarks>
    public static IEndpointRouteBuilder MapQuery<TQuery, TResult>(this IEndpointRouteBuilder endpoints, string path)
        where TQuery : IQuery<TResult>
    {
        WithResults<TResult>(endpoints.MapGet(path, async ([AsParameters] TQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var result = await dispatcher.QueryAsync(query, cancellationToken);
            return result.ToHttpResult();
        }));

        return endpoints;
    }

    /// <summary>
    /// The one OpenAPI response declaration for all three mapping helpers
    /// (ui_typed-openapi-responses): a typed 200 plus ProblemDetails errors.
    /// </summary>
    private static void WithResults<TResult>(RouteHandlerBuilder builder)
    {
        builder
            .Produces<TResult>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    /// <summary>
    /// LADR-0003 "Errors": <see cref="Result{T}"/> failures become RFC 9457
    /// ProblemDetails, and this is the one mapping from failure code to status
    /// code. Suffix/exact-matched against the stable codes the WI-4/WI-6/WI-7
    /// layers already produce (Person.cs, PersonLoader.cs, MartenEventStore.cs) —
    /// a later work item's codes fall into the right bucket here without this
    /// file changing, as long as they follow the same "*.notFound" convention.
    /// Success with advisories (kanban/in-progress
    /// /should-level-minima-warn-dont-refuse.md WI-2) stays 200; the value is
    /// carried beside the warnings in one envelope, the same defects-style
    /// extension mechanism failures use. Empty advisories return the value
    /// bare, byte-identical to before.
    /// </summary>
    private static IResult ToHttpResult<T>(this Result<T> result) =>
        result.Match(
            onSuccess: value => result.Advisories.Count == 0
                ? Results.Ok(value)
                : Results.Json(new { value, warnings = result.Advisories }),
            onFailure: failure => Results.Problem(
                statusCode: StatusCodeFor(failure.Code!),
                title: failure.Code,
                detail: failure.Message,
                extensions: failure.Defects.Count == 0
                    ? null
                    : new Dictionary<string, object?> { ["defects"] = failure.Defects }));

    private static int StatusCodeFor(string code) => code switch
    {
        _ when code.EndsWith(".notFound", StringComparison.Ordinal) => StatusCodes.Status404NotFound,
        // authentication-and-authorisation.md WI-9 step 8. auth.policyMissing
        // is 500 deliberately: the pipeline fails closed (a message type with
        // no policy row is a wiring bug, and the WI-10 totality test should
        // make it unreachable — a 400 would read as the caller's fault).
        "auth.notAuthenticated" => StatusCodes.Status401Unauthorized,
        "auth.forbidden" or "auth.capturePolicy.denied" => StatusCodes.Status403Forbidden,
        // ss_capture-policy-modes.md WI-2 (D10 step 8): the own-entry refusal
        // is an authorisation refusal like the rest of the capture-policy
        // family — 403 with the existing auth.* ProblemDetails shape (title is
        // the stable code), never the 400 default. Without this row the new
        // code would fall into the default bucket.
        "auth.capturePolicy.notOwnEntry" => StatusCodes.Status403Forbidden,
        // Security review 2026-09-16. 403 not 401: the identity itself
        // validated — what is untrustworthy is the token's unverified email
        // claim, which is the caller's token to fix at the IdP.
        "auth.signIn.emailNotVerified" => StatusCodes.Status403Forbidden,
        // Security review 2026-09-17 (secure-automatic-identity-linking.md).
        // 403 not 401: the identity is valid — what is refused is the email
        // the command carries, which the caller can fix (keep the stored
        // address, or verify the new one at the IdP) or delegate to an
        // organiser.
        "auth.contact.emailOwnership" => StatusCodes.Status403Forbidden,
        // 409 not 404/403: the verified email matched a real person that
        // already holds a linked sign-in — automatic linking would merge
        // accounts, so it is refused; an organiser binds the identity
        // explicitly (/bind-identity).
        "auth.signIn.explicitLinkRequired" => StatusCodes.Status409Conflict,
        // ui_production-oidc-sign-in.md: the /userinfo fallback reached the
        // handler but the IdP could not be asked — a downstream outage, not
        // a caller fault, so 502 rather than the 400 default bucket.
        "auth.signIn.identityLookupFailed" => StatusCodes.Status502BadGateway,
        "auth.policyMissing" => StatusCodes.Status500InternalServerError,
        // ui_task-round-entries-read.md D5: an Entry the Competition cannot
        // place is a data defect, not the caller's fault — 500 like
        // auth.policyMissing, never the 400 default.
        "taskRoundEntries.inconsistent" => StatusCodes.Status500InternalServerError,
        "eventStore.streamAlreadyExists" => StatusCodes.Status409Conflict,
        "eventStore.concurrencyConflict" => StatusCodes.Status409Conflict,
        "eventStore.uniqueConstraintViolation" => StatusCodes.Status409Conflict,
        "person.lastOrganiser" => StatusCodes.Status409Conflict,
        "person.roleAlreadyHeld" => StatusCodes.Status409Conflict,
        // pilot-groups.md WI-7 — exactly three new rows; every other new code
        // lands in an existing row with no file change:
        // - pilotGroup.nameTaken → 409 (the person.roleAlreadyHeld
        //   precedent above: a set-membership already held);
        // - pilotGroup.memberAlreadyPresent → 409 (same precedent);
        // - pilotGroup.memberNotFound → 404 via its own explicit row — the
        //   .notFound suffix row does NOT catch it (it requires the literal
        //   ".notFound" boundary), so without the row it would 400.
        // pilotGroup.notFound → 404 via the existing .notFound suffix row
        // (no change); pilotGroup.unknownPerson → 400 default (the
        // registerCompetitor.personNotFound precedent, likewise no dotted
        // suffix); pilotGroup.name.blank, pilotGroup.members.duplicate,
        // pilotGroup.deleted, pilotGroup.alreadyDeleted,
        // pilotGroup.ownerMissing → 400 default (no suffix, no row).
        "pilotGroup.nameTaken" => StatusCodes.Status409Conflict,
        "pilotGroup.memberAlreadyPresent" => StatusCodes.Status409Conflict,
        "pilotGroup.memberNotFound" => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status400BadRequest,
    };
}
