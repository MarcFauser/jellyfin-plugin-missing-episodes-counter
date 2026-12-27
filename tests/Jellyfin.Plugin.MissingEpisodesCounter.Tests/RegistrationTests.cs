using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.MissingEpisodesCounter.Server;
using Jellyfin.Plugin.MissingEpisodesCounter.Web;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// How the plugin gets in front of the server's services.
/// </summary>
public sealed class RegistrationTests
{
    private interface IGreeter
    {
        string Greet();
    }

    [Theory]
    [InlineData("type")]
    [InlineData("factory")]
    [InlineData("instance")]
    public void AServiceIsWrappedHoweverItWasRegistered(string how)
    {
        var services = new ServiceCollection();
        _ = how switch
        {
            "type" => services.AddSingleton<IGreeter, Greeter>(),
            "factory" => services.AddSingleton<IGreeter>(_ => new Greeter()),
            _ => services.AddSingleton<IGreeter>(new Greeter())
        };
        services.Decorate<IGreeter>((_, original) => new Loud(original));

        using var provider = services.BuildServiceProvider();

        Assert.Equal("hello!", provider.GetRequiredService<IGreeter>().Greet());
        Assert.Same(provider.GetRequiredService<IGreeter>(), provider.GetRequiredService<IGreeter>());
        Assert.Single(provider.GetServices<IGreeter>());
    }

    /// <summary>As when another plugin does the same.</summary>
    [Fact]
    public void AServiceCanBeWrappedTwice()
    {
        var services = new ServiceCollection().AddSingleton<IGreeter, Greeter>();
        services.Decorate<IGreeter>((_, original) => new Loud(original));
        services.Decorate<IGreeter>((_, original) => new Loud(original));

        using var provider = services.BuildServiceProvider();

        Assert.Equal("hello!!", provider.GetRequiredService<IGreeter>().Greet());
    }

    [Fact]
    public void TheLastRegistrationIsTheOneThatIsWrapped()
    {
        var services = new ServiceCollection().AddSingleton<IGreeter>(new Greeter("old")).AddSingleton<IGreeter>(new Greeter("new"));
        services.Decorate<IGreeter>((_, original) => new Loud(original));

        using var provider = services.BuildServiceProvider();

        Assert.Equal("new!", provider.GetRequiredService<IGreeter>().Greet());
    }

    [Fact]
    public void TheOriginalIsStillDisposed()
    {
        Greeter? greeter = null;
        var services = new ServiceCollection().AddSingleton<IGreeter, Greeter>();
        services.Decorate<IGreeter>((_, original) => new Loud(greeter = (Greeter)original));

        using (var provider = services.BuildServiceProvider())
        {
            provider.GetRequiredService<IGreeter>();
        }

        Assert.True(greeter!.Disposed);
    }

    [Fact]
    public void AServiceThatIsNotThereIsAnError()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() => services.Decorate<IGreeter>((_, original) => original));
        Assert.Empty(services);
    }

    [Fact]
    public void ThePluginWrapsBothServicesAndAddsThePageFilter()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(Fake.Of<IUserDataManager>());
        services.AddSingleton(Fake.Of<IDtoService>());
        services.AddSingleton(Fake.Of<IDbContextFactory<JellyfinDbContext>>());
        services.AddSingleton(Fake.Of<IItemTypeLookup>());
        services.AddSingleton(Fake.Of<IItemQueryHelpers>());

        new ServiceRegistrator().RegisterServices(services, null!);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Assert.IsType<UserDataManagerDecorator>(provider.GetRequiredService<IUserDataManager>());
        Assert.IsType<DtoServiceDecorator>(provider.GetRequiredService<IDtoService>());
        Assert.IsType<ScriptTagFilter>(Assert.Single(provider.GetServices<IStartupFilter>()));
    }

    /// <summary>The server then logs the error and disables the plugin.</summary>
    [Fact]
    public void WithoutTheServersServicesThePluginRegistersNothing()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() => new ServiceRegistrator().RegisterServices(services, null!));
        Assert.Empty(services);
    }

    private sealed class Greeter(string text = "hello") : IGreeter, IDisposable
    {
        public Greeter()
            : this("hello")
        {
        }

        public bool Disposed { get; private set; }

        public string Greet() => text;

        public void Dispose() => Disposed = true;
    }

    private sealed class Loud(IGreeter original) : IGreeter
    {
        public string Greet() => original.Greet() + "!";
    }
}
