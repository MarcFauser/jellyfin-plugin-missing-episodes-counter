using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using Jellyfin.Plugin.MissingEpisodesCounter.Server;
using Jellyfin.Plugin.MissingEpisodesCounter.Web;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.MissingEpisodesCounter;

/// <summary>
/// Puts the plugin's parts into the server.
/// </summary>
/// <remarks>
/// The server calls this after it has registered its own services (<c>ApplicationHost.cs</c>, v12.4,
/// lines 490 and 492), so they are there to be wrapped.
/// </remarks>
public sealed class ServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        // First, because it throws when the server no longer has one of the two. The server then logs
        // that and disables the plugin, with nothing else of it registered.
        serviceCollection.Decorate<IUserDataManager>(static (services, original) =>
            new UserDataManagerDecorator(original, services.GetRequiredService<CheckMarkCorrector>()));
        serviceCollection.Decorate<IDtoService>(static (services, original) =>
            new DtoServiceDecorator(original, services.GetRequiredService<CheckMarkCorrector>()));

        serviceCollection.AddSingleton<MissingEpisodeCounter>();
        serviceCollection.AddSingleton<CheckMarkCorrector>();
        serviceCollection.AddSingleton<ClientScript>();
        serviceCollection.AddSingleton<IStartupFilter, ScriptTagFilter>();
    }
}
