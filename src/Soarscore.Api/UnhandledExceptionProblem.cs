namespace Soarscore.Api;

internal static class UnhandledExceptionProblem
{
    private static readonly Action<ILogger, string, PathString, Exception> UnhandledRequest =
        LoggerMessage.Define<string, PathString>(LogLevel.Error, new EventId(1, nameof(UnhandledRequest)), "Unhandled exception for {Method} {Path}");

    // Caught inside CORS, not by UseExceptionHandler: that clears response headers, dropping
    // Access-Control-Allow-Origin and leaving the browser an opaque CORS failure instead of the 500.
    public static void UseUnhandledExceptionProblem(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && !context.Response.HasStarted)
            {
                UnhandledRequest(app.Logger, context.Request.Method, context.Request.Path, ex);
                await Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: "server.unexpectedError")
                    .ExecuteAsync(context);
            }
        });
}
