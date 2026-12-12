// Seeds mock personas through the real command path as the system actor, before the API takes
// requests. Re-running is a no-op; a seeding failure stops the host.

using System.Diagnostics.CodeAnalysis;
using Soarscore.Application;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.People;
using Soarscore.Domain;
using Soarscore.Domain.People;

namespace Soarscore.Api.Auth;

// CA1812: DI activates this host through AddHostedService, which the analyzer cannot see.
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
    Justification = "Activated via DI as an IHostedService (AddHostedService<MockPersonaSeederHost>() in Composition.cs, mock mode only); never directly instantiated.")]
internal sealed partial class MockPersonaSeederHost(
    MockAuthOptions options,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<MockPersonaSeederHost> logger) : IHostedService
{
    // CA1873: the minted token is the payload of this line, logged once per persona per boot,
    // so eager evaluation is intended.
    [SuppressMessage("Performance", "CA1873:Evaluation of this argument may be expensive and unnecessary if logging is disabled",
        Justification = "Runs once at startup, one line per persona: the minted token is the message payload itself, so evaluating it eagerly is the intended behaviour.")]
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        // Seeding is not a user request and the carrier defaults to anonymous, so bind the system
        // actor explicitly.
        if (scope.ServiceProvider.GetService<RequestCaller>() is { } caller)
        {
            caller.User = new SystemCurrentUser();
        }
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
        var people = scope.ServiceProvider.GetRequiredService<IPeopleQuery>();

        foreach (var persona in options.Personas)
        {
            var personId = await EnsurePersonAsync(dispatcher, people, persona, cancellationToken);
            await EnsureRolesAsync(dispatcher, people, persona, personId, cancellationToken);

            // Tokens are handed out on the console: there is no mock-token endpoint or UI.
            LogPersonaToken(
                logger,
                persona.Name,
                persona.Email,
                MockTokens.Mint(options, persona, clock.GetUtcNow()));
        }

        LogSeeded(logger, options.Personas.Count);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Source-generated logging, so the token is minted only when the level is enabled.
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Mock persona \"{Name}\" <{Email}> — Authorization: Bearer {Token}")]
    private static partial void LogPersonaToken(ILogger logger, string name, string email, string token);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Mock personas seeded: {Count} configured — sign in with POST /link-sign-in, resolve with GET /who-am-i.")]
    private static partial void LogSeeded(ILogger logger, int count);

    // Identity link first (the unique (provider, subject) index arbitrates), then the persona's
    // email so an API-registered person gets the mock identity, else create.
    private static async Task<PersonId> EnsurePersonAsync(
        IDispatcher dispatcher, IPeopleQuery people, MockPersona persona, CancellationToken cancellationToken)
    {
        if (await people.FindIdentityAsync("mock", persona.Slug, cancellationToken) is { } match)
        {
            return match.PersonId;
        }

        if (await people.FindByEmailAsync(persona.Email, cancellationToken) is { } existing)
        {
            var bound = await RequireAsync(
                dispatcher.SendAsync(new BindIdentity(existing.Id, "mock", persona.Slug), cancellationToken),
                $"binding the mock identity of persona \"{persona.Name}\"");
            return bound;
        }

        var registered = await RequireAsync(
            dispatcher.SendAsync(
                new RegisterPerson(persona.Name, new ContactDetails { Email = persona.Email }, null),
                cancellationToken),
            $"registering persona \"{persona.Name}\"");

        return await RequireAsync(
            dispatcher.SendAsync(new BindIdentity(registered, "mock", persona.Slug), cancellationToken),
            $"binding the mock identity of persona \"{persona.Name}\"");
    }

    private static async Task EnsureRolesAsync(
        IDispatcher dispatcher, IPeopleQuery people, MockPersona persona, PersonId personId, CancellationToken cancellationToken)
    {
        var summaries = await people.FindByIdsAsync([personId], cancellationToken);
        var held = summaries.Count > 0 ? summaries[0].Roles : [];

        foreach (var role in persona.Roles.Where(role => !held.Contains(role)))
        {
            await RequireAsync(
                dispatcher.SendAsync(new GrantRole(personId, role), cancellationToken),
                $"granting {role} to persona \"{persona.Name}\"");
        }
    }

    // A dispatcher failure here is a wiring bug or a config error — both fail
    // the boot (Value throws on failure; IsSuccess checked first).
    private static async Task<T> RequireAsync<T>(Task<Result<T>> result, string what)
    {
        var outcome = await result;
        if (!outcome.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Mock persona seeding failed while {what}: {outcome.Code} — {outcome.Message}");
        }

        return outcome.Value;
    }
}
