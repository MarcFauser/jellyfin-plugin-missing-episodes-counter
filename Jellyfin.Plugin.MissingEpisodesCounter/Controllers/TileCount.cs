using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Controllers;

/// <summary>
/// The unwatched episodes of one season or series.
/// </summary>
/// <param name="Id">The id of the season or series.</param>
/// <param name="Available">How many of them have a file. This is Jellyfin's own number.</param>
/// <param name="Missing">How many of them have none, missing and announced ones together.</param>
public sealed record TileCount(Guid Id, int Available, int Missing);
