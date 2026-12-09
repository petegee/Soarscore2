// Wiring factored out of Program.cs so the WI-2 route-shape reflection test
// (Soarscore.Architecture.Tests) can build the same WebApplication in-memory
// and enumerate its EndpointDataSource without starting Kestrel or opening an
// HTTP client — "driven without HTTP testing tools" (LADR-0003).

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Soarscore.Api.Auth;
using Soarscore.Api.Commands;
using Soarscore.Api.Queries;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.CompetitionClasses;
using Soarscore.Application.Commands.Competitions;
using Soarscore.Application.Commands.Entries;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Commands.PilotGroups;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.Entries;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Queries.PilotGroups;
using Soarscore.Application.Queries.Scoring;
using Soarscore.Application.Queries.Tapes;
using Soarscore.Application.Tapes;
using Soarscore.Domain.Competitions;
using Soarscore.Domain.Entries;
using Soarscore.Domain.People;
using Soarscore.Domain.PilotGroups;
using Soarscore.Domain.PublishedClassDefinition;
using Soarscore.Infrastructure;
using Soarscore.Infrastructure.Auth;

namespace Soarscore.Api;

internal static class Composition
{
    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // The auth mode is validated FIRST — a misconfigured or Production-refused
        // mode is a loud crash at boot, never a silently open or mock-keyed API.
        // Everything auth-shaped below branches on this one value.
        var auth = AuthSettings.From(builder.Configuration, builder.Environment.IsProduction());
        var corsOrigins = CorsOrigins(builder.Configuration);

        AddSoarscoreServices(builder, auth, corsOrigins);

        // The production defence, chunked bodies included; UseRequestBodyCap
        // adds the declared-length refusal that TestServer also honours.
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Limits.MaxRequestBodySize = ClassDefinitionIngestion.MaxPayloadBytes);

        var app = builder.Build();

        UseSoarscoreMiddleware(app, auth, corsOrigins);

        app.MapCommands();
        app.MapQueries();

        return app;
    }

    // Service registrations, in dependency order: core, handlers, auth, hosted
    // services, then CORS.
    private static void AddSoarscoreServices(WebApplicationBuilder builder, AuthSettings auth, string[] corsOrigins)
    {
        AddCoreServices(builder);
        AddPersonAndClassHandlerRegistrations(builder);
        AddCompetitionHandlerRegistrations(builder);
        AddTeamHandlerRegistrations(builder);
        AddEntryAndScoringHandlerRegistrations(builder);
        AddAuthServices(builder, auth);
        AddStartupHostedServices(builder);
        if (corsOrigins.Length > 0)
        {
            builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));
        }
    }

    private static void AddCoreServices(WebApplicationBuilder builder)
    {
        builder.Services.AddOpenApi(options => options.AddDocumentTransformer(new BearerSecurityScheme()));

        // RFC 9457 ProblemDetails via IProblemDetailsService — Results.Problem()
        // delegates to this once registered.
        builder.Services.AddProblemDetails();

        // What POST /publish-class-definition binds its body through, and what
        // every response is written with. Only adds to ASP.NET's Web defaults
        // (already camelCase). Strict numbers make every numeric schema emit
        // `number`, not `number | string`; responses share these options, so
        // numbers serialise as numbers. The ingestion depth ceiling lives in the
        // payload middleware below, not here: OpenAPI schema generation shares
        // these options and needs room for ClassDefinition's schema.
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
            foreach (var converter in ClassDefinitionIngestion.Options.Converters)
            {
                options.SerializerOptions.Converters.Add(converter);
            }
        });

        builder.Services.AddSoarscoreInfrastructure(builder.Configuration);

        // Scoped, not Singleton: Dispatcher resolves the Scoped handlers below
        // through the provider its constructor captures; a Singleton would
        // capture the root provider and resolve every handler against the root
        // scope rather than the request's.
        builder.Services.AddScoped<IDispatcher, Dispatcher>();
    }

    private static void AddPersonAndClassHandlerRegistrations(WebApplicationBuilder builder)
    {
        // One registration per handler — no assembly scanning (LADR-0003
        // "Command/query dispatch": inspectable over convention-magic).
        builder.Services.AddScoped<ICommandHandler<RegisterPerson, PersonId>, RegisterPersonHandler>();
        builder.Services.AddScoped<ICommandHandler<RenamePerson, PersonId>, RenamePersonHandler>();
        builder.Services.AddScoped<ICommandHandler<ChangePersonContactDetails, PersonId>, ChangePersonContactDetailsHandler>();
        builder.Services.AddScoped<ICommandHandler<ChangePersonClubAffiliation, PersonId>, ChangePersonClubAffiliationHandler>();
        builder.Services.AddScoped<IQueryHandler<FindPeople, IReadOnlyList<PersonSummary>>, FindPeopleHandler>();
        builder.Services.AddScoped<IQueryHandler<GetPerson, Person>, GetPersonHandler>();

        // The sign-in/role/capture-policy/identity-binding commands and the
        // /who-am-i identity bridge. Registered in every mode — the routes are
        // mapped in every mode and HandlerRegistrationTests resolves every mapped
        // handler; under none-mode the pipeline is absent, so these behave as
        // their plain pre-auth handlers would.
        builder.Services.AddScoped<ICommandHandler<LinkSignIn, LinkSignInResult>, LinkSignInHandler>();
        builder.Services.AddScoped<ICommandHandler<GrantRole, PersonId>, GrantRoleHandler>();
        builder.Services.AddScoped<ICommandHandler<RevokeRole, PersonId>, RevokeRoleHandler>();
        builder.Services.AddScoped<ICommandHandler<ConfigureCapturePolicy, CompetitionId>, ConfigureCapturePolicyHandler>();
        builder.Services.AddScoped<ICommandHandler<BindIdentity, PersonId>, BindIdentityHandler>();
        builder.Services.AddScoped<IQueryHandler<WhoAmI, CurrentUserView>, WhoAmIHandler>();

        builder.Services.AddScoped<ICommandHandler<PublishClassDefinition, string>, PublishClassDefinitionHandler>();
        builder.Services.AddScoped<IQueryHandler<FindClassDefinitions, IReadOnlyList<ClassDefinitionSummary>>, FindClassDefinitionsHandler>();
        builder.Services.AddScoped<IQueryHandler<GetClassDefinition, ClassDefinition>, GetClassDefinitionHandler>();

        // The read-only tape catalogue — one Singleton filled once at startup
        // (TapeCatalogueHost below), read by both tape queries.
        builder.Services.AddSingleton<TapeCatalogue>();
        builder.Services.AddSingleton<ITapeCatalogue>(sp => sp.GetRequiredService<TapeCatalogue>());
        builder.Services.AddScoped<IQueryHandler<FindTapes, IReadOnlyList<TapeView>>, FindTapesHandler>();
        builder.Services.AddScoped<IQueryHandler<GetTape, TapeView>, GetTapeHandler>();
    }

    private static void AddCompetitionHandlerRegistrations(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<ICommandHandler<CreateCompetition, CompetitionId>, CreateCompetitionHandler>();
        builder.Services.AddScoped<ICommandHandler<RegisterCompetitor, CompetitorId>, RegisterCompetitorHandler>();
        builder.Services.AddScoped<ICommandHandler<WithdrawCompetitor, CompetitorId>, WithdrawCompetitorHandler>();
        builder.Services.AddScoped<ICommandHandler<DrawPhase, CompetitionId>, DrawPhaseHandler>();
        builder.Services.AddScoped<ICommandHandler<PrescribeDraw, CompetitionId>, PrescribeDrawHandler>();
        builder.Services.AddScoped<ICommandHandler<AcceptDraw, CompetitionId>, AcceptDrawHandler>();
        builder.Services.AddScoped<ICommandHandler<RejectDraw, CompetitionId>, RejectDrawHandler>();
        builder.Services.AddScoped<ICommandHandler<BindParameter, CompetitionId>, BindParameterHandler>();
        builder.Services.AddScoped<ICommandHandler<DeclareInstruments, CompetitionId>, DeclareInstrumentsHandler>();
        builder.Services.AddScoped<ICommandHandler<CorrectInstrumentDeclaration, CompetitionId>, CorrectInstrumentDeclarationHandler>();
        builder.Services.AddScoped<ICommandHandler<CompleteTaskRound, CompetitionId>, CompleteTaskRoundHandler>();
        builder.Services.AddScoped<ICommandHandler<ReopenTaskRound, CompetitionId>, ReopenTaskRoundHandler>();
        builder.Services.AddScoped<ICommandHandler<AnnulTaskRound, CompetitionId>, AnnulTaskRoundHandler>();
        builder.Services.AddScoped<ICommandHandler<FinaliseCompetition, CompetitionId>, FinaliseCompetitionHandler>();
        builder.Services.AddScoped<ICommandHandler<RecordCompetitionPenalty, CompetitionId>, RecordCompetitionPenaltyHandler>();
        builder.Services.AddScoped<ICommandHandler<RecordDiscretionaryPenalty, CompetitionId>, RecordDiscretionaryPenaltyHandler>();
        builder.Services.AddScoped<ICommandHandler<AppendReflightGroup, GroupId>, AppendReflightGroupHandler>();
        builder.Services.AddScoped<ICommandHandler<AssignGroupSpots, GroupId>, AssignGroupSpotsHandler>();
        builder.Services.AddScoped<ICommandHandler<RecordReflightRuling, CompetitionId>, RecordReflightRulingHandler>();
        builder.Services.AddScoped<ICommandHandler<RecordTieBreakOutcome, CompetitionId>, RecordTieBreakOutcomeHandler>();
        builder.Services.AddScoped<IQueryHandler<FindCompetitions, IReadOnlyList<CompetitionSummary>>, FindCompetitionsHandler>();
        builder.Services.AddScoped<IQueryHandler<GetCompetition, CompetitionView>, GetCompetitionHandler>();
        builder.Services.AddScoped<IQueryHandler<GetCompetitionEventLog, CompetitionEventLogView>, GetCompetitionEventLogHandler>();
        builder.Services.AddScoped<IQueryHandler<GetCompetitionPenalties, IReadOnlyList<CompetitionPenaltyView>>, GetCompetitionPenaltiesHandler>();
        builder.Services.AddScoped<IQueryHandler<GetPersonEventLog, EventLogStreamView>, GetPersonEventLogHandler>();
        builder.Services.AddScoped<IQueryHandler<GetClassDefinitionEventLog, EventLogStreamView>, GetClassDefinitionEventLogHandler>();
        builder.Services.AddScoped<IQueryHandler<GetCompetitionRoster, CompetitionRosterView>, GetCompetitionRosterHandler>();
    }

    private static void AddTeamHandlerRegistrations(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<ICommandHandler<DefineScoringTeam, ScoringTeamId>, DefineScoringTeamHandler>();
        builder.Services.AddScoped<ICommandHandler<DefineProtectionGroup, ProtectionGroupId>, DefineProtectionGroupHandler>();
        builder.Services.AddScoped<ICommandHandler<AssignScoringTeamMembership, CompetitionId>, AssignScoringTeamMembershipHandler>();
        builder.Services.AddScoped<ICommandHandler<ClearScoringTeamMembership, CompetitionId>, ClearScoringTeamMembershipHandler>();
        builder.Services.AddScoped<ICommandHandler<AddProtectionGroupMember, CompetitionId>, AddProtectionGroupMemberHandler>();
        builder.Services.AddScoped<ICommandHandler<RemoveProtectionGroupMember, CompetitionId>, RemoveProtectionGroupMemberHandler>();
        builder.Services.AddScoped<ICommandHandler<ProtectScoringTeam, ProtectionGroupId>, ProtectScoringTeamHandler>();
        builder.Services.AddScoped<ICommandHandler<ConfigureTeamClassification, CompetitionId>, ConfigureTeamClassificationHandler>();
        builder.Services.AddScoped<ICommandHandler<ConfigureBackToBackPolicy, CompetitionId>, ConfigureBackToBackPolicyHandler>();
        builder.Services.AddScoped<IQueryHandler<GetTeamRosters, TeamRostersView>, GetTeamRostersHandler>();
        builder.Services.AddScoped<IQueryHandler<ScoreTeamStandings, TeamStandingsView>, ScoreTeamStandingsHandler>();
        builder.Services.AddScoped<IQueryHandler<GetDrawProtectionDiagnostics, DrawProtectionDiagnosticsView>, GetDrawProtectionDiagnosticsHandler>();
        builder.Services.AddScoped<IQueryHandler<GetDrawMatrix, DrawMatrixView>, GetDrawMatrixHandler>();
    }

    private static void AddEntryAndScoringHandlerRegistrations(WebApplicationBuilder builder)
    {
        builder.Services.AddScoped<ICommandHandler<OpenEntry, EntryId>, OpenEntryHandler>();
        builder.Services.AddScoped<ICommandHandler<OpenFlight, EntryId>, OpenFlightHandler>();
        builder.Services.AddScoped<ICommandHandler<CaptureMeasurement, EntryId>, CaptureMeasurementHandler>();
        builder.Services.AddScoped<ICommandHandler<AmendMeasurement, EntryId>, AmendMeasurementHandler>();
        builder.Services.AddScoped<ICommandHandler<AnnulEntry, EntryId>, AnnulEntryHandler>();
        builder.Services.AddScoped<ICommandHandler<RecordEntryPenalty, EntryId>, RecordEntryPenaltyHandler>();
        builder.Services.AddScoped<IQueryHandler<FindEntries, IReadOnlyList<EntrySummary>>, FindEntriesHandler>();
        builder.Services.AddScoped<IQueryHandler<GetEntry, EntryView>, GetEntryHandler>();
        builder.Services.AddScoped<IQueryHandler<GetTaskRoundEntries, IReadOnlyList<EntryView>>, GetTaskRoundEntriesHandler>();

        // An organiser's pilot-group working sets: five commands plus the
        // picker-list and single-group queries.
        builder.Services.AddScoped<ICommandHandler<CreatePilotGroup, PilotGroupId>, CreatePilotGroupHandler>();
        builder.Services.AddScoped<ICommandHandler<RenamePilotGroup, PilotGroupId>, RenamePilotGroupHandler>();
        builder.Services.AddScoped<ICommandHandler<AddPilotGroupMember, PilotGroupId>, AddPilotGroupMemberHandler>();
        builder.Services.AddScoped<ICommandHandler<RemovePilotGroupMember, PilotGroupId>, RemovePilotGroupMemberHandler>();
        builder.Services.AddScoped<ICommandHandler<DeletePilotGroup, PilotGroupId>, DeletePilotGroupHandler>();
        builder.Services.AddScoped<IQueryHandler<FindMyPilotGroups, IReadOnlyList<PilotGroupSummary>>, FindMyPilotGroupsHandler>();
        builder.Services.AddScoped<IQueryHandler<GetPilotGroup, PilotGroupView>, GetPilotGroupHandler>();

        builder.Services.AddScoped<IQueryHandler<GetTaskRoundRecording, TaskRoundRecordingView>, GetTaskRoundRecordingHandler>();
        builder.Services.AddScoped<IQueryHandler<ScoreTaskRound, IReadOnlyList<GroupScoreView>>, ScoreTaskRoundHandler>();
        builder.Services.AddScoped<IQueryHandler<ScoreCompetition, CompetitionScoreView>, ScoreCompetitionHandler>();
        builder.Services.AddScoped<IQueryHandler<GetPendingTieBreaks, PendingTieBreaksView>, GetPendingTieBreaksHandler>();
        builder.Services.AddScoped<IQueryHandler<GetCompetitionProgress, CompetitionProgressView>, GetCompetitionProgressHandler>();
    }

    // The mode-dispatched auth registrations. Under "none" this registers nothing
    // auth-shaped (no bearer validation, no pipeline, no HttpCurrentUser), which
    // is the byte-identical default every existing test runs under.
    private static void AddAuthServices(WebApplicationBuilder builder, AuthSettings auth)
    {
        builder.Services.AddSingleton(new AuthBootstrap(auth.BootstrapOrganisers));

        if (auth.Mode is AuthMode.Mock or AuthMode.Oidc)
        {
            // One HttpCurrentUser per request, bound by the middleware below.
            // RequestCaller is the per-scope carrier; CallerAccessToken carries the
            // raw bearer token for the /userinfo fallback, which needs the token
            // itself, not just the ClaimsPrincipal.
            builder.Services.AddScoped<HttpCurrentUser>();
            builder.Services.AddScoped<RequestCaller>();
            builder.Services.AddScoped<CallerAccessToken>();
            builder.Services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<RequestCaller>().User);
            builder.Services.AddScoped<IAuthorizationPipeline, AuthorizationPipeline>();

            builder.Services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options => ConfigureJwtBearer(options, auth));

            if (auth.Mode is AuthMode.Mock)
            {
                // The persona set is seeded (and its bearer tokens printed) at
                // startup, before the web host — refused in Production.
                builder.Services.AddSingleton(auth.Mock!);
                builder.Services.AddHostedService<MockPersonaSeederHost>();
            }

            if (auth.Mode is AuthMode.Oidc)
            {
                // The /userinfo fallback behind LinkSignIn. Oidc-only. The
                // HttpClient is a singleton owned by the container; the provider is
                // scoped because it reads the request's bearer token. Plain
                // HttpClient, not IHttpClientFactory: one IdP endpoint, one
                // low-frequency call shape.
                builder.Services.AddSingleton(new OidcUserInfoOptions(auth.Domain!));
                builder.Services.AddSingleton(_ => new HttpClient
                {
                    BaseAddress = new Uri($"https://{auth.Domain}/"),
                    Timeout = TimeSpan.FromSeconds(5),
                });
                builder.Services.AddScoped<IUserInfoProvider, OidcUserInfoProvider>();
            }
        }
        else
        {
            // none-mode truly registers nothing auth-shaped — the stock anonymous
            // principal keeps the port total, no IAuthorizationPipeline resolves.
            builder.Services.AddSingleton<ICurrentUser, AnonymousCurrentUser>();
        }
    }

    private static void AddStartupHostedServices(WebApplicationBuilder builder)
    {
        // Registered hosted services start before the generic web host (Kestrel),
        // so the seed corpus and the tape catalogue are published before the API
        // accepts a request.
        builder.Services.AddHostedService<Seeding.ClassCorpusSeederHost>();
        builder.Services.AddHostedService<Seeding.TapeCatalogueHost>();
    }

    private static void UseSoarscoreMiddleware(WebApplication app, AuthSettings auth, string[] corsOrigins)
    {
        // The integrators guide — middleware, not routing, so it adds no endpoint
        // and the route-shape reflection test is unaffected.
        app.UseStaticFiles();

        // Only when origins are configured; after UseStaticFiles (CORS is for the
        // API surface) and before any endpoint executes.
        if (corsOrigins.Length > 0)
        {
            app.UseCors();
        }

        UseRequestBodyCap(app);

        if (auth.Mode is AuthMode.Mock or AuthMode.Oidc)
        {
            UseAuthenticationAndIdentity(app);
        }

        UseClassDefinitionDepthCeiling(app);

        app.MapOpenApi();

        // Swashbuckle's Swagger UI at /swagger — the UI is the only thing
        // Swashbuckle supplies; the spec has exactly one generator. Served in
        // every environment.
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "Soarscore v1");
            options.DocumentTitle = "Soarscore API";
        });
    }

    // UseAuthentication runs the JwtBearer handler; the middleware after it binds
    // the principal to the request scope's ICurrentUser and rebinds the scope's
    // RequestCaller. UseAuthorization is deliberately ABSENT: the authorization
    // pipeline (resolved by Dispatcher.Invoke before any handler) is the single
    // enforcement point. Under none-mode this is never called.
    private static void UseAuthenticationAndIdentity(WebApplication app)
    {
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            var caller = context.RequestServices.GetRequiredService<RequestCaller>();
            var user = context.RequestServices.GetRequiredService<HttpCurrentUser>();
            await user.BindAsync(context.User, context.RequestAborted);
            caller.User = user;
            // The /userinfo fallback needs the raw access token, which JwtBearer
            // does not hand to the principal — captured here from the Authorization
            // header into the scoped carrier.
            var header = context.Request.Headers.Authorization.ToString();
            context.RequestServices.GetRequiredService<CallerAccessToken>().Token =
                header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? header["Bearer ".Length..].Trim()
                    : null;
            await next();
        });
    }

    // Refuses a POST whose declared Content-Length exceeds the cap with 413,
    // before authentication and model binding. TestServer enforces no body limit
    // of its own, so this is what makes the cap observable there; Kestrel's
    // server-wide limit covers bodies with no declared length.
    private static void UseRequestBodyCap(WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                && context.Request.ContentLength > ClassDefinitionIngestion.MaxPayloadBytes)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return;
            }

            await next();
        });
    }

    // The nesting-depth ceiling for the class-definition route, ahead of model
    // binding: the depth walk enforces LADR-0002 §4's nesting bound with the
    // same parser semantics before binding parses at the shared default. Scoped
    // to this one path; every other endpoint's body is small and shallow.
    private static void UseClassDefinitionDepthCeiling(WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                && context.Request.Path.Equals("/publish-class-definition", StringComparison.OrdinalIgnoreCase))
            {
                // The body is buffered (already size-capped by the server-wide limit) and walked once
                // with Utf8JsonReader at the ingestion MaxDepth, so a JsonException
                // means malformed JSON or depth beyond the ceiling, both rejected as
                // a 400. The buffered bytes are put back for binding to parse.
                await using var buffered = new MemoryStream();
                await context.Request.Body.CopyToAsync(buffered, context.RequestAborted);
                var body = buffered.ToArray();
                try
                {
                    var reader = new Utf8JsonReader(
                        body, new JsonReaderOptions { MaxDepth = ClassDefinitionIngestion.MaxDepth });
                    while (reader.Read())
                    {
                        // Walking to the end is the point: a JsonException is the signal.
                    }
                }
                catch (JsonException ex)
                {
                    await Results.Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        title: "class-definition.ingestion.invalid-json",
                        detail: ex.Message).ExecuteAsync(context);
                    return;
                }

                context.Request.Body = new MemoryStream(body);
            }

            await next();
        });
    }

    /// <summary>
    /// The JwtBearer wiring, one of two shapes per mode. Under "mock" (and under
    /// "oidc" when a static signing key is configured) the validation parameters
    /// are pinned wholesale: issuer + audience + symmetric key, no Authority
    /// metadata retrieval. Under plain "oidc" the handler discovers from the
    /// Auth0 domain at first request. MapInboundClaims stays off in every
    /// authenticated mode (the middleware reads <c>sub</c>, <c>email</c>,
    /// <c>name</c> at their wire names) and the principal's name claim is
    /// <c>sub</c>.
    /// </summary>
    private static void ConfigureJwtBearer(JwtBearerOptions options, AuthSettings auth)
    {
        options.MapInboundClaims = false;

        if (auth.Mode is AuthMode.Mock)
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "sub",
                ValidIssuer = MockAuthOptions.Issuer,
                ValidAudience = auth.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(auth.Mock!.SigningKey),
            };
        }
        else if (auth.StaticSigningKey is { } key)
        {
            // oidc with a pinned static key: the issuer is still the IdP
            // domain — only the signing-key discovery is bypassed.
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "sub",
                ValidIssuer = $"https://{auth.Domain}/",
                ValidAudience = auth.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key),
            };
        }
        else
        {
            options.Authority = $"https://{auth.Domain}/";
            options.Audience = auth.Audience;
            options.TokenValidationParameters.NameClaimType = "sub";
        }
    }

    /// <summary>
    /// Where allowed origins come from: <c>Soarscore:Cors:Origins</c> (an array
    /// in appsettings) first, then the flat env alias
    /// <c>SOARSCORE_CORS_ORIGINS</c> (comma-separated) — the same flat-alias
    /// convention as <c>SOARSCORE_STORE</c>, because the deployments that need
    /// this set configuration as environment variables. Empty is the normal
    /// case: same-origin callers need nothing.
    /// </summary>
    // CA1859: the only caller passes builder.Configuration, which is statically
    // a ConfigurationManager — the concrete type avoids interface dispatch on
    // every key lookup.
    private static string[] CorsOrigins(ConfigurationManager configuration)
    {
        var origins = configuration.GetSection("Soarscore:Cors:Origins").Get<string[]>();
        if (origins is { Length: > 0 })
        {
            return origins;
        }

        var alias = configuration["SOARSCORE_CORS_ORIGINS"];
        return string.IsNullOrWhiteSpace(alias)
            ? []
            : alias.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }
}
