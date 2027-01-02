using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Xin.Libs.Framework.Middleware;

namespace Xin.Libs.Framework;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCommandHandlersFromAssembly(
        this IServiceCollection services,
        Assembly assembly
    )
    {
        var handlers = FindHandlers(assembly, typeof(ICommandHandler<,>));
        foreach (var (contract, implementation) in handlers)
        {
            services.AddScoped(contract, implementation);
        }

        return services;
    }

    public static IServiceCollection AddQueryHandlersFromAssembly(
        this IServiceCollection services,
        Assembly assembly
    )
    {
        var handlers = FindHandlers(assembly, typeof(IQueryHandler<,>));
        foreach (var (contract, implementation) in handlers)
        {
            services.AddScoped(contract, implementation);
        }

        return services;
    }

    public static IServiceCollection AddEventHandlersFromAssembly(
        this IServiceCollection services,
        Assembly assembly
    )
    {
        var handlers = FindHandlers(assembly, typeof(IEventHandler<>));
        foreach (var (contract, implementation) in handlers)
        {
            var eventType = contract.GetGenericArguments()[0];
            services.AddKeyedScoped(typeof(IEventHandler), eventType, implementation);
        }

        return services;
    }

    public static IServiceCollection AddApplicationFrameworkServices(
        this IServiceCollection services
    )
    {
        services.AddScoped<ICommandBus, CommandBus>();
        services.AddScoped<IQueryBus, QueryBus>();
        services.AddScoped<IEventSink, EventSink>();
        services.AddScoped<IUnitOfWorkExecutionContext, UnitOfWorkExecutionContext>();

        return services;
    }

    public static IServiceCollection AddApplicationFrameworkMiddleware(
        this IServiceCollection services
    )
    {
        services.AddScoped(typeof(ICommandMiddleware<,>), typeof(AfterCommitActionsMiddleware<,>));
        services.AddScoped(typeof(ICommandMiddleware<,>), typeof(DispatchEventsMiddleware<,>));
        services.AddScoped(typeof(ICommandMiddleware<,>), typeof(UnitOfWorkMiddleware<,>));

        return services;
    }

    private static IEnumerable<(Type Contract, Type Implementation)> FindHandlers(
        Assembly assembly,
        Type definition
    )
    {
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface)
                continue;

            foreach (var contract in type.GetInterfaces())
            {
                if (contract.IsGenericType && contract.GetGenericTypeDefinition() == definition)
                    yield return (contract, type);
            }
        }
    }
}
