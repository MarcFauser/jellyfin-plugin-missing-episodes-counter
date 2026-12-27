using System;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.MissingEpisodesCounter;

/// <summary>
/// Entry point of the plugin. Jellyfin discovers plugin assemblies through this class; what the
/// plugin adds to the server is listed in <see cref="ServiceRegistrator"/>.
/// </summary>
/// <remarks>
/// There is nothing to configure, so Jellyfin's empty <see cref="BasePluginConfiguration"/> is
/// used as it is. The non-generic <see cref="BasePlugin"/> would be the obvious base class for
/// that, but only the generic one fills in the version and the assembly path (v12.4,
/// <c>BasePluginOfT.cs</c>, line 57).
/// </remarks>
public class Plugin : BasePlugin<BasePluginConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Plugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Instance of the <see cref="IApplicationPaths"/> interface.</param>
    /// <param name="xmlSerializer">Instance of the <see cref="IXmlSerializer"/> interface.</param>
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
    }

    /// <inheritdoc />
    public override string Name => "Missing Episodes Counter";

    /// <inheritdoc />
    public override string Description =>
        "Counts missing and announced episodes as unwatched, for users who display them. A season or " +
        "series gets its check mark only when every episode is watched, and the web interface shows " +
        "the full number: blue when all of them are there, orange when some are missing, red when " +
        "all of them are.";

    /// <inheritdoc />
    /// <remarks>
    /// Fixed for the life of the plugin: Jellyfin recognizes an installed plugin by it.
    /// </remarks>
    public override Guid Id => Guid.Parse("c41b7c50-5207-4c00-9739-03c8bdbbb972");
}
