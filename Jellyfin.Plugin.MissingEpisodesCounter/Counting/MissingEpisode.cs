using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// An entry Jellyfin has for an episode without a file, missing or announced.
/// </summary>
/// <param name="Id">The id of the entry.</param>
/// <param name="SeriesKey">The presentation key of its series.</param>
/// <param name="Season">The season number.</param>
/// <param name="Number">The episode number.</param>
/// <param name="Watched">Whether the user has marked it as watched.</param>
internal readonly record struct MissingEpisode(Guid Id, string SeriesKey, int Season, int Number, bool Watched);
