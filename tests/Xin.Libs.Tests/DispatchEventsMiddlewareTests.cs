using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xin.Libs.Framework;
using Xin.Libs.Framework.Middleware;
using Xin.Libs.Results;
using Xunit;

namespace Xin.Libs.Tests;

public class DispatchEventsMiddlewareTests
{
    [Fact]
    public async Task DispatchesBaseHandlersOnceForADerivedEvent()
    {
        var sink = new EventSink();
        var opened = new AccountOpened(7);
        sink.Add(opened);

        var baseHandler = new AccountEventHandler();
        var sharedHandler = new SharedAccountHandler();
        var services = new KeyedEventHandlerProvider();
        services.Add(typeof(AccountEvent), baseHandler);
        services.Add(typeof(AccountOpened), sharedHandler);
        services.Add(typeof(AccountEvent), sharedHandler);

        var middleware = CreateMiddleware(services, sink, new UnitOfWorkExecutionContext());
        var result = await middleware.HandleAsync(new SampleCommand(), SuccessfulNext);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Equal(1, baseHandler.Calls);
        Assert.Same(opened, baseHandler.LastEvent);
        Assert.Equal(1, sharedHandler.Calls);
        Assert.Same(opened, sharedHandler.LastEvent);
        Assert.Empty(sink.Drain());
    }

    [Fact]
    public async Task ReturnsTheFirstHandlerFailure()
    {
        var sink = new EventSink();
        sink.Add(new AccountOpened(7));

        var error = new BusinessRuleViolationError("Account is closed");
        var failing = new FailingAccountHandler(error);
        var later = new AccountEventHandler();
        var services = new KeyedEventHandlerProvider();
        services.Add(typeof(AccountOpened), failing);
        services.Add(typeof(AccountEvent), later);

        var middleware = CreateMiddleware(services, sink, new UnitOfWorkExecutionContext());
        var result = await middleware.HandleAsync(new SampleCommand(), SuccessfulNext);

        Assert.True(result.IsFailure);
        Assert.Same(error, result.Error);
        Assert.Equal(0, later.Calls);
    }

    [Fact]
    public async Task NestedExecutionDoesNotDispatchEvents()
    {
        var sink = new EventSink();
        var opened = new AccountOpened(7);
        sink.Add(opened);

        var handler = new AccountEventHandler();
        var services = new KeyedEventHandlerProvider();
        services.Add(typeof(AccountOpened), handler);

        var context = new UnitOfWorkExecutionContext();
        using (context.Enter())
        using (context.Enter())
        {
            Assert.Equal(2, context.Depth);
            var middleware = CreateMiddleware(services, sink, context);
            var result = await middleware.HandleAsync(new SampleCommand(), SuccessfulNext);

            Assert.True(result.IsSuccess);
            Assert.Equal(42, result.Value);
        }

        Assert.Equal(0, handler.Calls);
        Assert.Equal<Event>(new Event[] { opened }, sink.Drain());
    }

    [Fact]
    public async Task ThrowsWhenHandlersKeepRaisingEvents()
    {
        var sink = new EventSink();
        sink.Add(new AccountOpened(7));

        var handler = new LoopingAccountHandler(sink);
        var services = new KeyedEventHandlerProvider();
        services.Add(typeof(AccountOpened), handler);

        var middleware = CreateMiddleware(services, sink, new UnitOfWorkExecutionContext());

        await Assert.ThrowsAsync<EventDispatchLimitException>(() =>
            middleware.HandleAsync(new SampleCommand(), SuccessfulNext)
        );
        Assert.Equal(25, handler.Calls);
    }

    private static DispatchEventsMiddleware<SampleCommand, int> CreateMiddleware(
        IServiceProvider services,
        IEventSink sink,
        IUnitOfWorkExecutionContext context
    ) => new(services, sink, context);

    private static Task<Result<int>> SuccessfulNext(
        SampleCommand command,
        CancellationToken cancellationToken
    ) => Task.FromResult(Result<int>.Success(42));

    private sealed record SampleCommand : ICommand<int>;

    private abstract record AccountEvent : Event;

    private sealed record AccountOpened(int Id) : AccountEvent;

    private sealed class AccountEventHandler : IEventHandler<AccountEvent>
    {
        public int Calls { get; private set; }

        public Event? LastEvent { get; private set; }

        public Task<Result<Unit>> HandleAsync(
            AccountEvent @event,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            LastEvent = @event;
            return Task.FromResult(Result<Unit>.Success(Unit.Value));
        }
    }

    private sealed class SharedAccountHandler : IEventHandler<AccountEvent>
    {
        public int Calls { get; private set; }

        public Event? LastEvent { get; private set; }

        public Task<Result<Unit>> HandleAsync(
            AccountEvent @event,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            LastEvent = @event;
            return Task.FromResult(Result<Unit>.Success(Unit.Value));
        }
    }

    private sealed class FailingAccountHandler : IEventHandler<AccountOpened>
    {
        private readonly Error _error;

        public FailingAccountHandler(Error error)
        {
            _error = error;
        }

        public Task<Result<Unit>> HandleAsync(
            AccountOpened @event,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Result<Unit>.Failure(_error));
    }

    private sealed class LoopingAccountHandler : IEventHandler<AccountOpened>
    {
        private readonly IEventSink _sink;

        public LoopingAccountHandler(IEventSink sink)
        {
            _sink = sink;
        }

        public int Calls { get; private set; }

        public Task<Result<Unit>> HandleAsync(
            AccountOpened @event,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            _sink.Add(new AccountOpened(Calls));
            return Task.FromResult(Result<Unit>.Success(Unit.Value));
        }
    }

    private sealed class KeyedEventHandlerProvider : IKeyedServiceProvider
    {
        private readonly Dictionary<Type, List<IEventHandler>> _handlers = new();

        public void Add(Type eventType, IEventHandler handler)
        {
            if (!_handlers.TryGetValue(eventType, out List<IEventHandler>? handlers))
            {
                handlers = new List<IEventHandler>();
                _handlers[eventType] = handlers;
            }

            handlers.Add(handler);
        }

        public object? GetService(Type serviceType) => null;

        public object? GetKeyedService(Type serviceType, object? serviceKey)
        {
            if (serviceKey is Type key && serviceType == typeof(IEnumerable<IEventHandler>))
            {
                return _handlers.TryGetValue(key, out List<IEventHandler>? handlers)
                    ? handlers
                    : Array.Empty<IEventHandler>();
            }

            return null;
        }

        public object GetRequiredKeyedService(Type serviceType, object? serviceKey) =>
            GetKeyedService(serviceType, serviceKey)
            ?? throw new InvalidOperationException(
                $"No keyed service '{serviceType}' for '{serviceKey}'."
            );
    }
}
