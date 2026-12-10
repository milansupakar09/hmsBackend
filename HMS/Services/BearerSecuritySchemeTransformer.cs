using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace HMS.Services
{
    // Adds the "Authorize" button to Swagger UI so you can paste a JWT.
    // (.NET 10 / Microsoft.OpenApi 2.x: types live in Microsoft.OpenApi, schemes are referenced with
    //  OpenApiSecuritySchemeReference, and the document-wide requirement list is document.Security.)
    public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
    {
        private const string SchemeName = "Bearer";

        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the token from POST /api/auth/login (without the word Bearer)."
            };

            document.Security ??= new List<OpenApiSecurityRequirement>();
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = new List<string>()
            });

            return Task.CompletedTask;
        }
    }
}
