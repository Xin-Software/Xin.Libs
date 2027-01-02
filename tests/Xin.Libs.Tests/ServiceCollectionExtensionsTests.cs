using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xin.Libs.Framework;
using Xin.Libs.Results;
using Xunit;

namespace Xin.Libs.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void RegistersEachCommandContractOnTheConcreteHandler()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddCommandHandlersFromAssembly(typeof(Handler).Assembly));

        Assert.All(services, d =>
        {
            Assert.Equal(ServiceLifetime.Scoped, d.Lifetime);
            Assert.Equal(typeof(ICommandHandler<,>), d.ServiceType.GetGenericTypeDefinition());
        });
        var open = Assert.Single(
            services,
            d => d.ServiceType == typeof(ICommandHandler<Open, int>)
        );
        var close = Assert.Single(
            services,
            d => d.ServiceType == typeof(ICommandHandler<Close, int>)
        );
        Assert.Equal(typeof(Handler), open.ImplementationType);
        Assert.Equal(typeof(Handler), close.ImplementationType);
    }

    [Fact]
    public void RegistersOnlyTheQueryContractForQueries()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddQueryHandlersFromAssembly(typeof(Handler).Assembly));

        Assert.All(services, d =>
            Assert.Equal(typeof(IQueryHandler<,>), d.ServiceType.GetGenericTypeDefinition())
        );
        var descriptor = Assert.Single(
            services,
            d => d.ServiceType == typeof(IQueryHandler<Count, int>)
        );
        Assert.Equal(typeof(Handler), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void RegistersScopedEventHandlersByEventType()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddEventHandlersFromAssembly(typeof(Handler).Assembly));

        Assert.All(services, descriptor =>
        {
            Assert.Equal(typeof(IEventHandler), descriptor.ServiceType);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            Assert.True(descriptor.IsKeyedService);
        });
        var opened = Assert.Single(services, d => d.KeyedImplementationType == typeof(Handler));
        Assert.Equal(typeof(Opened), opened.ServiceKey);
    }

    private sealed record Open : ICommand<int>;
    private sealed record Close : ICommand<int>;
    private sealed record Count : IQuery<int>;
    private sealed record Opened : Event;

    private abstract class BaseHandler : ICommandHandler<Open, int>
    {
        public Task<Result<int>> HandleAsync(Open command, CancellationToken ct) =>
            Task.FromResult(Result<int>.Success(1));
    }

    private sealed class Handler : BaseHandler, ICommandHandler<Close, int>,
        IQueryHandler<Count, int>, IEventHandler<Opened>
    {
        public Task<Result<int>> HandleAsync(Close command, CancellationToken ct) =>
            Task.FromResult(Result<int>.Success(0));

        public Task<Result<int>> HandleAsync(Count query, CancellationToken ct) =>
            Task.FromResult(Result<int>.Success(1));

        public Task<Result<Unit>> HandleAsync(Opened @event, CancellationToken ct) =>
            Task.FromResult(Result<Unit>.Success(Unit.Value));
    }
}
