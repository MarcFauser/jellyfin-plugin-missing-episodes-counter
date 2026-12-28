using System.Collections.Generic;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Controllers;

/// <summary>
/// The answer to a request for counts.
/// </summary>
/// <param name="Enabled">Whether the user displays missing episodes. If not, none is counted as missing.</param>
/// <param name="Tiles">The counts, for those of the requested items that are seasons or series.</param>
public sealed record TileCounts(bool Enabled, IReadOnlyList<TileCount> Tiles);
