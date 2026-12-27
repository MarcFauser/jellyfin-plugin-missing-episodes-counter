using System;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Server;

/// <summary>
/// Wraps a service that is registered already.
/// </summary>
internal static class ServiceDecoration
{
    /// <summary>
    /// Replaces the registration in effect for <typeparamref name="TService"/> by one that wraps it.
    /// </summary>
    /// <remarks>
    /// The original moves to a key nobody else knows, so the container still creates and disposes it
    /// exactly as it was registered - as a type, by a factory or as an instance. That also holds when
    /// another plugin has wrapped the service before.
    /// </remarks>
    /// <typeparam name="TService">The service to wrap.</typeparam>
    /// <param name="services">The registrations.</param>
    /// <param name="wrap">Builds the wrapper around the original.</param>
    /// <exception cref="InvalidOperationException">The service is not registered.</exception>
    public static void Decorate<TService>(this IServiceCollection services, Func<IServiceProvider, TService, TService> wrap)
        where TService : class
    {
        // The last registration is the one that is resolved.
        var index = services.Count - 1;
        while (index >= 0 && (services[index].ServiceType != typeof(TService) || services[index].IsKeyedService))
        {
            index--;
        }

        if (index < 0)
        {
            throw new InvalidOperationException($"The server has not registered {typeof(TService).FullName}.");
        }

        var original = services[index];
        var key = new object();

        services[index] = new ServiceDescriptor(
            typeof(TService),
            provider => wrap(provider, provider.GetRequiredKeyedService<TService>(key)),
            original.Lifetime);
        services.Add(WithKey(original, key));
    }

    private static ServiceDescriptor WithKey(ServiceDescriptor original, object key)
    {
        if (original.ImplementationInstance is { } instance)
        {
            return new ServiceDescriptor(original.ServiceType, key, instance);
        }

        if (original.ImplementationFactory is { } factory)
        {
            return new ServiceDescriptor(original.ServiceType, key, (provider, _) => factory(provider), original.Lifetime);
        }

        return new ServiceDescriptor(original.ServiceType, key, original.ImplementationType!, original.Lifetime);
    }
}
