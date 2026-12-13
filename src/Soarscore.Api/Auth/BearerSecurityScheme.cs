// Adds the bearer scheme so Swagger UI accepts a pasted token. No per-operation requirement:
// the pipeline enforces access, and none-mode validates nothing.

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Soarscore.Api.Auth;

internal sealed class BearerSecurityScheme : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste a bearer JWT — an IdP-issued token, or a mock persona token printed at "
                          + "startup under Soarscore:Auth:Mode=mock.",
        };

        return Task.CompletedTask;
    }
}
