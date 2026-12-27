// Wiring lives apart from Program.cs so the route-shape test can build the app in memory and
// enumerate its endpoints without Kestrel or HTTP.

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

        // Validated first: a misconfigured or Production-refused mode crashes at boot. Everything
        // auth-shaped below branches on this value.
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

        // JSON options for request binding and responses; strict numbers keep schemas `number`. The
        // depth ceiling is middleware, since OpenAPI generation needs these options deep.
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

        // Scoped, not Singleton: a Singleton Dispatcher would resolve every scoped handler from the
        // root provider rather than the request's scope.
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

        // Registered in every mode because the routes are mapped in every mode; under none-mode there
        // is no pipeline in front of these handlers.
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
        builder.Services.AddScoped<IQueryHandler<FindMyCompetitions, IReadOnlyList<MyCompetition>>, FindMyCompetitionsHandler>();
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

    // Under "none" this registers nothing auth-shaped.
    private static void AddAuthServices(WebApplicationBuilder builder, AuthSettings auth)
    {
        builder.Services.AddSingleton(new AuthBootstrap(auth.BootstrapOrganisers));

        if (auth.Mode is AuthMode.Mock or AuthMode.Oidc)
        {
            // One HttpCurrentUser per request. CallerAccessToken carries the raw bearer token, which the
            // /userinfo fallback needs.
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
                // /userinfo fallback behind LinkSignIn, oidc only. Scoped because it reads the request's
                // token; plain HttpClient since there is one endpoint called rarely.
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
        // Hosted services start before Kestrel, so seed corpus and tape catalogue are published
        // before the first request.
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

        app.UseUnhandledExceptionProblem();
        UseRequestBodyCap(app);

        if (auth.Mode is AuthMode.Mock or AuthMode.Oidc)
        {
            UseAuthenticationAndIdentity(app);
        }

        UseClassDefinitionDepthCeiling(app);

        app.MapOpenApi();

        // Swashbuckle supplies only the UI; the spec has exactly one generator.
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "Soarscore v1");
            options.DocumentTitle = "Soarscore API";
        });
    }

    // UseAuthorization is deliberately absent: the Dispatcher's authorization pipeline is the
    // single enforcement point.
    private static void UseAuthenticationAndIdentity(WebApplication app)
    {
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            var caller = context.RequestServices.GetRequiredService<RequestCaller>();
            var user = context.RequestServices.GetRequiredService<HttpCurrentUser>();
            await user.BindAsync(context.User, context.RequestAborted);
            caller.User = user;
            // JwtBearer does not hand the raw token to the principal, and /userinfo needs it.
            var header = context.Request.Headers.Authorization.ToString();
            context.RequestServices.GetRequiredService<CallerAccessToken>().Token =
                header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                    ? header["Bearer ".Length..].Trim()
                    : null;
            await next();
        });
    }

    // Refuses an oversize declared Content-Length with 413 before auth and binding. TestServer has
    // no body limit; Kestrel's server limit covers undeclared lengths.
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

    // Enforces the class-definition nesting bound ahead of model binding, for this path only;
    // other bodies are small and shallow.
    private static void UseClassDefinitionDepthCeiling(WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsPost(context.Request.Method)
                && context.Request.Path.Equals("/publish-class-definition", StringComparison.OrdinalIgnoreCase))
            {
                // A JsonException means malformed or too deeply nested JSON, rejected as 400. The buffered
                // bytes are put back for binding.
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
    /// Mock mode, or oidc with a static key, pins issuer, audience and key; plain oidc discovers
    /// from the Auth0 domain. Claims keep their wire names and the name claim is <c>sub</c>.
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
    /// Origins come from <c>Soarscore:Cors:Origins</c>, else comma-separated
    /// <c>SOARSCORE_CORS_ORIGINS</c>; empty is normal. Concrete parameter type for CA1859.
    /// </summary>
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
