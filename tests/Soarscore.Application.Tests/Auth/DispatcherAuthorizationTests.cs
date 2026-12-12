// The Dispatcher's policy step: a denial returns before the handler is resolved, an allowance
// flows through, and with no pipeline registered dispatch is unchanged.

using AwesomeAssertions;
using Soarscore.Application.Auth;
using Soarscore.Application.Commands.People;
using Soarscore.Application.Queries.CompetitionClasses;
using Soarscore.Application.Queries.Competitions;
using Soarscore.Application.Queries.People;
using Soarscore.Application.Tests.Common.Competitions;
using Soarscore.Domain;
using Soarscore.Domain.People;
using Xunit;

namespace Soarscore.Application.Tests.Auth;

public class DispatcherAuthorizationTests
{
    // Deliberately absent from CommandPolicyTable, to prove the fail-closed backstop.
    private sealed record UnmappedProbe(string Text) : ICommand<string>;

    private sealed class SpyRegisterPersonHandler : ICommandHandler<RegisterPerson, PersonId>
    {
        public bool Invoked { get; private set; }

        public Task<Result<PersonId>> HandleAsync(RegisterPerson command, CancellationToken cancellationToken)
        {
            Invoked = true;
            return Task.FromResult(Result<PersonId>.Success(PersonId.New()));
        }
    }

    private static readonly RegisterPerson Command =
        new("Tama Ropata", new ContactDetails { Email = "tama@example.org" }, null);

    private static readonly ICurrentUser Organiser =
        new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Organiser]);

    private static readonly ICurrentUser Competitor =
        new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Competitor]);

    private static (Dispatcher Dispatcher, SpyRegisterPersonHandler Handler, FakeEventStore Store) Build(
        ICurrentUser user, bool withPipeline, bool withHandler)
    {
        var handler = new SpyRegisterPersonHandler();
        var store = new FakeEventStore();
        var services = new Dictionary<Type, object>
        {
            [typeof(ICommandHandler<RegisterPerson, PersonId>)] = handler,
            [typeof(IEventStore)] = store,
        };
        var provider = new FakeServiceProvider(services);
        if (withPipeline)
        {
            services[typeof(IAuthorizationPipeline)] = new AuthorizationPipeline(user, provider);
        }

        if (!withHandler)
        {
            services.Remove(typeof(ICommandHandler<RegisterPerson, PersonId>));
        }

        return (new Dispatcher(provider), handler, store);
    }

    [Fact]
    public async Task A_pipeline_denial_fails_the_dispatch_without_resolving_or_running_the_handler()
    {
        // No handler is registered, so a skipped denial would throw missing-handler instead. A
        // competitor gets auth.forbidden; anonymous would 401 first.
        var (dispatcher, _, _) = Build(Competitor, withPipeline: true, withHandler: false);

        var result = await dispatcher.SendAsync(Command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.forbidden");
        result.Message.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task A_pipeline_denial_never_runs_the_handler_or_touches_the_store()
    {
        var (dispatcher, handler, store) = Build(Competitor, withPipeline: true, withHandler: true);

        var result = await dispatcher.SendAsync(Command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.forbidden");
        handler.Invoked.Should().BeFalse();
        store.Streams.Should().BeEmpty();
    }

    [Fact]
    public async Task A_message_type_absent_from_the_table_fails_closed()
    {
        var (dispatcher, _, store) = Build(Organiser, withPipeline: true, withHandler: false);

        var result = await dispatcher.SendAsync(new UnmappedProbe("hello"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.policyMissing");
        store.Streams.Should().BeEmpty();
    }

    [Fact]
    public async Task A_query_denial_blocks_its_handler_the_same_way()
    {
        // Queries share the policy step: a denied query must fail without resolving its handler.
        var services = new Dictionary<Type, object>();
        var provider = new FakeServiceProvider(services);
        services[typeof(IAuthorizationPipeline)] = new AuthorizationPipeline(new FakeCurrentUser(), provider);
        var dispatcher = new Dispatcher(provider);

        var result = await dispatcher.QueryAsync(new WhoAmI(), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.notAuthenticated");
    }

    [Fact]
    public async Task The_roster_query_is_organiser_only()
    {
        // FindPeople is organiser-only: the roster's contact details and roles are not a competitor's.
        var services = new Dictionary<Type, object>();
        var provider = new FakeServiceProvider(services);
        services[typeof(IAuthorizationPipeline)] = new AuthorizationPipeline(Competitor, provider);
        var dispatcher = new Dispatcher(provider);

        var result = await dispatcher.QueryAsync(new FindPeople(null, null), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Code.Should().Be("auth.forbidden");
    }

    [Fact]
    public async Task A_pipeline_allowance_flows_to_the_handler_exactly_as_before()
    {
        var (dispatcher, handler, store) = Build(Organiser, withPipeline: true, withHandler: true);

        var result = await dispatcher.SendAsync(Command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        handler.Invoked.Should().BeTrue();
        store.Streams.Should().BeEmpty(); // the spy handler appends nothing; the point is the pipeline ran first
    }

    [Fact]
    public async Task With_no_pipeline_registered_the_dispatch_behaves_exactly_as_before()
    {
        var (dispatcher, handler, _) = Build(new FakeCurrentUser(), withPipeline: false, withHandler: true);

        var result = await dispatcher.SendAsync(Command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        handler.Invoked.Should().BeTrue();
    }

    // Audit reads are gated; against the empty store, passing the gate shows as the handler's notFound.
    private static Dispatcher AuditDispatcher(ICurrentUser user)
    {
        var services = new Dictionary<Type, object>();
        var provider = new FakeServiceProvider(services);
        var store = new Soarscore.Application.Tests.Common.Entries.FakeEventStore();
        services[typeof(IAuthorizationPipeline)] = new AuthorizationPipeline(user, provider);
        services[typeof(IQueryHandler<GetPersonEventLog, EventLogStreamView>)] = new GetPersonEventLogHandler(store);
        services[typeof(IQueryHandler<GetClassDefinitionEventLog, EventLogStreamView>)] = new GetClassDefinitionEventLogHandler(store);
        return new Dispatcher(provider);
    }

    [Fact]
    public async Task The_person_audit_log_is_self_or_organiser()
    {
        var self = new FakeCurrentUser(IsAuthenticated: true, PersonId: PersonId.New(), HeldRoles: [PersonRole.Competitor]);
        var ct = TestContext.Current.CancellationToken;

        (await AuditDispatcher(self).QueryAsync(new GetPersonEventLog(self.PersonId!.Value), ct)).Code.Should().Be("person.notFound");
        (await AuditDispatcher(self).QueryAsync(new GetPersonEventLog(PersonId.New()), ct)).Code.Should().Be("auth.forbidden");
        (await AuditDispatcher(Organiser).QueryAsync(new GetPersonEventLog(PersonId.New()), ct)).Code.Should().Be("person.notFound");
    }

    [Fact]
    public async Task The_class_definition_audit_log_is_organiser_only()
    {
        var ct = TestContext.Current.CancellationToken;
        var query = new GetClassDefinitionEventLog("0000000000000000000000000000000000000000000000000000000000000000");

        (await AuditDispatcher(Competitor).QueryAsync(query, ct)).Code.Should().Be("auth.forbidden");
        (await AuditDispatcher(Organiser).QueryAsync(query, ct)).Code.Should().Be("classDefinition.notFound");
    }
}
