// The only routing surface, GET and POST only: nothing else calls MapGet/MapPost and friends,
// and a route-shape test fails the build on a slip.

using Soarscore.Application;
using Soarscore.Domain;

namespace Soarscore.Api.Routing;

internal static class EndpointRouteBuilderExtensions
{
    /// <summary>POST — a Command, bound from the JSON body, never the query string.</summary>
    /// <remarks>200 is the bare <typeparamref name="TResult"/>, or <c>{value, warnings}</c> with advisories.</remarks>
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

    /// <summary>POST — a command with no body fields; a missing body and <c>{}</c> both work.</summary>
    /// <remarks>502: /link-sign-in, the only user, fails when the identity provider is unreachable.</remarks>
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

    /// <summary>GET — a Query, bound from the query string, never a body.</summary>
    /// <remarks>200 is the bare <typeparamref name="TResult"/>; queries carry no advisories.</remarks>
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

    /// <summary>The one mapping from failure code to status, as RFC 9457 ProblemDetails.</summary>
    /// <remarks>Success with advisories stays 200 in a value-plus-warnings envelope.</remarks>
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
        // auth.policyMissing is 500: the pipeline fails closed on a message with no policy row,
        // which is a wiring bug and not the caller's fault.
        "auth.notAuthenticated" => StatusCodes.Status401Unauthorized,
        "auth.forbidden" or "auth.capturePolicy.denied" => StatusCodes.Status403Forbidden,
        // An authorisation refusal like the rest of the capture-policy family, so 403, not the
        // 400 default.
        "auth.capturePolicy.notOwnEntry" => StatusCodes.Status403Forbidden,
        // 403 not 401: the identity validated; the unverified email claim is for the caller to fix
        // at the identity provider.
        "auth.signIn.emailNotVerified" => StatusCodes.Status403Forbidden,
        // 403 not 401: the identity is valid; the command's email is refused, which the caller can
        // fix or delegate to an organiser.
        "auth.contact.emailOwnership" => StatusCodes.Status403Forbidden,
        // 409: the verified email matches a person who already has a sign-in, and automatic linking
        // would merge accounts. An organiser binds it explicitly.
        "auth.signIn.explicitLinkRequired" => StatusCodes.Status409Conflict,
        // The identity provider could not be asked: a downstream outage, so 502, not 400.
        "auth.signIn.identityLookupFailed" => StatusCodes.Status502BadGateway,
        "auth.policyMissing" => StatusCodes.Status500InternalServerError,
        // An Entry the Competition cannot place is a data defect, not the caller's fault: 500.
        "taskRoundEntries.inconsistent" => StatusCodes.Status500InternalServerError,
        "eventStore.streamAlreadyExists" => StatusCodes.Status409Conflict,
        "eventStore.concurrencyConflict" => StatusCodes.Status409Conflict,
        "eventStore.uniqueConstraintViolation" => StatusCodes.Status409Conflict,
        "person.lastOrganiser" => StatusCodes.Status409Conflict,
        "person.roleAlreadyHeld" => StatusCodes.Status409Conflict,
        // memberNotFound needs its own 404 row because the suffix row requires a literal ".notFound";
        // the already-held conflicts are 409.
        "pilotGroup.nameTaken" => StatusCodes.Status409Conflict,
        "pilotGroup.memberAlreadyPresent" => StatusCodes.Status409Conflict,
        "pilotGroup.memberNotFound" => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status400BadRequest,
    };
}
