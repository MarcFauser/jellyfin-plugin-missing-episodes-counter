using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Controllers;

/// <summary>
/// The unwatched episodes of one season or series.
/// </summary>
/// <param name="Id">The id of the season or series.</param>
/// <param name="Available">How many of them have a file. Each episode counts once, however many files it has.</param>
/// <param name="Missing">How many of them have none, missing and announced ones together.</param>
/// <param name="ExtraFiles">How many files Jellyfin's own number of unwatched episodes has on top of <paramref name="Available"/>.</param>
public sealed record TileCount(Guid Id, int Available, int Missing, int ExtraFiles);
